using System.Collections.Generic;
using Krab.Shows.ShirtMeetsLausbub.World.Lake;
using PrefsGUI;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arrangement
{
    // Dropping: the things held in front become things of the world where they are, fall straight down by physics
    // (a box each, bouncing a little, knocking into each other) onto the ground (the lake's bed where the lake is
    // shown), and stay until, landed, the camera no longer sees them. Falling they keep the front layer's look; landed they
    // are subjects (WorldCutoutIds.Falling / Dropped). The arrangement goes off, and comes back with new things.
    public sealed partial class WorldArrangement
    {
        // Each kind's ids from WorldCutoutIds.Falling / Dropped, below the next range and 65535.
        private const int FallingIdRange = 260;
        private const int DroppedIdRange = 250;
        // At most this many at once (each kind's range holds them all); the oldest go first.
        private const int MaxDropped = DroppedIdRange - 1;
        // Gone if they somehow fall through the ground.
        private const float LostBelow = -100f;
        private const float GroundSize = 20000f;
        private const int LakeRings = 24;
        // A multiple of 8, so the square around the lake has a point at each corner.
        private const int LakeSegments = 48;
        // Half the side of the square the lake's mesh fills; boxes are the ground beyond it.
        private const float LakeSquare = 50f;

        private readonly PrefsFloat _gravity = new(Key + "Drop Gravity", 9.81f);
        private readonly List<(Thing Thing, Vector3 Position, Quaternion Turn)> _placed = new();
        private readonly List<DroppedThing> _dropped = new();
        private readonly Plane[] _frustum = new Plane[6];

        private GameObject _ground;
        private Collider _flatGround;
        private readonly List<Collider> _lakeGround = new();
        private Mesh _lakeMesh;
        private PhysicsMaterial _bounce;
        private Transform _droppedRoot;
        private bool _droppedDrawn;
        private bool _droppedFrozen;

        private sealed class DroppedThing
        {
            public Thing Thing;
            public Rigidbody Body;
            public BoxCollider Box;
            public ArrangementDroppedBody Contact;
            public Vector3 Velocity;
            public Vector3 AngularVelocity;
        }

        private void FixedUpdate()
        {
            if (_dropped.Count == 0) return;

            Freeze(WorldClock.Frozen);
            if (_droppedFrozen) return;

            var gravity = Vector3.down * Mathf.Max(0f, _gravity.Get());
            foreach (var dropped in _dropped)
            {
                if (dropped.Body) dropped.Body.AddForce(gravity, ForceMode.Acceleration);
            }
        }

        /// <summary>The things held now fall into the world; the arrangement goes off, to come back with others.</summary>
        private void Drop()
        {
            if (!_drawn || _placed.Count == 0) return;

            UpdateGround();
            _dropBeat = CurrentBeat();
            _stuck.Clear();
            foreach (var (thing, position, turn) in _placed)
            {
                if (InGround(thing, position, turn))
                    _stuck.Add((thing, position, turn));
                else
                    _dropped.Add(CreateDropped(thing, position, turn));
            }

            _placed.Clear();
            while (_dropped.Count > MaxDropped)
                RemoveDropped(0);

            _lastLayout = Layout;
            _layout.Set(0);
            Shuffle();
        }

        private void ClearDropped()
        {
            _stuck.Clear();
            for (var i = _dropped.Count - 1; i >= 0; i--)
                RemoveDropped(i);
        }

        // Where they are now; those landed that the camera no longer sees are gone (falling, they stay out of view).
        private void DrawDropped()
        {
            _droppedDrawn = false;
            if (_dropped.Count == 0) return;

            UpdateGround();
            GeometryUtility.CalculateFrustumPlanes(_camera, _frustum);
            for (var i = _dropped.Count - 1; i >= 0; i--)
            {
                var dropped = _dropped[i];
                if (!dropped.Body || dropped.Body.position.y < LostBelow ||
                    dropped.Contact.Landed && !GeometryUtility.TestPlanesAABB(_frustum, BoundsOf(dropped)))
                    RemoveDropped(i);
            }

            if (_dropped.Count == 0) return;

            _falling.Clear();
            _landed.Clear();
            var bounds = BoundsOf(_dropped[0]);
            foreach (var dropped in _dropped)
            {
                var body = dropped.Body.transform;
                dropped.Thing.AddTo(dropped.Contact.Landed ? _landed : _falling, body.position, body.rotation);
                bounds.Encapsulate(BoundsOf(dropped));
            }

            var share = FallingLight();
            _falling.Draw(_camera, gameObject.layer, bounds, new Vector4(share, 0f, 0f, 0f), share, _city, _lake);
            _landed.Draw(_camera, gameObject.layer, bounds, Vector4.zero, 0f, _city, _lake);
            _droppedDrawn = true;
        }

        // From its drawn pose (a collider's own bounds wait for the physics to catch up with a new object).
        private static Bounds BoundsOf(DroppedThing dropped)
        {
            var body = dropped.Body.transform;
            var half = dropped.Box.size * 0.5f;
            var axes = body.rotation;
            var extents = Abs(axes * Vector3.right) * half.x + Abs(axes * Vector3.up) * half.y +
                          Abs(axes * Vector3.forward) * half.z;
            return new Bounds(body.position, extents * 2f);

            static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
        }

        private DroppedThing CreateDropped(Thing thing, Vector3 position, Quaternion turn)
        {
            if (!_droppedRoot)
                _droppedRoot = new GameObject("World Arrangement Dropped") { hideFlags = HideFlags.DontSave }.transform;

            var size = Vector3.Max(thing.Size, Vector3.one * 0.1f);
            var go = new GameObject("Dropped") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_droppedRoot, false);
            go.transform.SetPositionAndRotation(position, turn);
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.sharedMaterial = _bounce;
            var body = go.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.mass = Mathf.Clamp(size.x * size.y * size.z, 0.05f, 5000f);
            body.linearDamping = 0.05f;
            body.angularDamping = 0.3f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            // Things placed into each other or into the ground part slowly instead of flying apart.
            body.maxDepenetrationVelocity = 3f;
            if (_droppedFrozen) body.isKinematic = true;
            return new DroppedThing
            {
                Thing = thing, Body = body, Box = box, Contact = go.AddComponent<ArrangementDroppedBody>()
            };
        }

        private void RemoveDropped(int index)
        {
            var body = _dropped[index].Body;
            if (body) Destroy(body.gameObject);
            _dropped.RemoveAt(index);
        }

        // While the world is frozen they hang where they are, and go on as they were going after.
        private void Freeze(bool frozen)
        {
            if (frozen == _droppedFrozen) return;

            _droppedFrozen = frozen;
            foreach (var dropped in _dropped)
            {
                var body = dropped.Body;
                if (!body) continue;

                if (frozen)
                {
                    dropped.Velocity = body.linearVelocity;
                    dropped.AngularVelocity = body.angularVelocity;
                    body.isKinematic = true;
                }
                else
                {
                    body.isKinematic = false;
                    body.linearVelocity = dropped.Velocity;
                    body.angularVelocity = dropped.AngularVelocity;
                }
            }
        }

        // The ground at height 0 and, where the lake is (around the origin), its bed.
        private void CreateGround()
        {
            _bounce = new PhysicsMaterial("World Arrangement Dropped")
            {
                bounciness = 0.35f,
                dynamicFriction = 0.5f,
                staticFriction = 0.6f,
                bounceCombine = PhysicsMaterialCombine.Maximum
            };
            _ground = new GameObject("World Arrangement Ground") { hideFlags = HideFlags.HideAndDontSave };
            var flat = _ground.AddComponent<BoxCollider>();
            flat.size = new Vector3(GroundSize, 10f, GroundSize);
            flat.center = new Vector3(0f, -5f, 0f);
            flat.sharedMaterial = _bounce;
            _flatGround = flat;
            _lakeMesh = LakeGroundMesh();
            var lake = _ground.AddComponent<MeshCollider>();
            lake.sharedMesh = _lakeMesh;
            lake.sharedMaterial = _bounce;
            _lakeGround.Add(lake);

            // Physics wants no long triangles: the flat ground around the lake's square is four boxes.
            var beyond = GroundSize * 0.5f - LakeSquare;
            var middle = LakeSquare + beyond * 0.5f;
            AddLakeBox(new Vector3(middle, 0f, 0f), new Vector3(beyond, GroundSize));
            AddLakeBox(new Vector3(-middle, 0f, 0f), new Vector3(beyond, GroundSize));
            AddLakeBox(new Vector3(0f, 0f, middle), new Vector3(LakeSquare * 2f, beyond));
            AddLakeBox(new Vector3(0f, 0f, -middle), new Vector3(LakeSquare * 2f, beyond));
            UpdateGround();

            // size is x and z.
            void AddLakeBox(Vector3 center, Vector2 size)
            {
                var box = _ground.AddComponent<BoxCollider>();
                box.size = new Vector3(size.x, 10f, size.y);
                box.center = center + Vector3.down * 5f;
                box.sharedMaterial = _bounce;
                _lakeGround.Add(box);
            }
        }

        private void UpdateGround()
        {
            if (!_ground) return;

            var lake = _lake && !_lake.Hidden;
            _flatGround.enabled = !lake;
            foreach (var collider in _lakeGround) collider.enabled = lake;
        }

        private void DestroyDropped()
        {
            ClearDropped();
            if (_droppedRoot) Destroy(_droppedRoot.gameObject);
            Destroy(_ground);
            Destroy(_lakeMesh);
            Destroy(_bounce);
        }

        // Rings about the origin down to the lake's bed (LakeLife.Bed), then flat out to the square about it.
        private static Mesh LakeGroundMesh()
        {
            var vertices = new List<Vector3> { Vector3.up * LakeLife.Bed(0f) };
            var triangles = new List<int>();
            var radii = new List<float>();
            for (var ring = 1; ring <= LakeRings; ring++)
                radii.Add(LakeLife.Radius * ring / LakeRings);
            foreach (var radius in radii)
            {
                for (var segment = 0; segment < LakeSegments; segment++)
                {
                    var angle = segment * Mathf.PI * 2f / LakeSegments;
                    vertices.Add(new Vector3(Mathf.Cos(angle) * radius, LakeLife.Bed(radius),
                        Mathf.Sin(angle) * radius));
                }
            }

            // The square's edge, at height 0 like the boxes beyond it.
            for (var segment = 0; segment < LakeSegments; segment++)
            {
                var angle = segment * Mathf.PI * 2f / LakeSegments;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var edge = direction * (LakeSquare / Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y)));
                vertices.Add(new Vector3(edge.x, 0f, edge.y));
            }

            radii.Add(LakeSquare);

            for (var segment = 0; segment < LakeSegments; segment++)
                AddTriangle(0, 1 + segment, 1 + (segment + 1) % LakeSegments);
            for (var ring = 0; ring < radii.Count - 1; ring++)
            {
                var inner = 1 + ring * LakeSegments;
                var outer = inner + LakeSegments;
                for (var segment = 0; segment < LakeSegments; segment++)
                {
                    var next = (segment + 1) % LakeSegments;
                    AddTriangle(inner + segment, outer + segment, outer + next);
                    AddTriangle(inner + segment, outer + next, inner + next);
                }
            }

            var mesh = new Mesh { name = "World Arrangement Lake Ground", hideFlags = HideFlags.HideAndDontSave };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;

            // Facing up, whichever way the points go round.
            void AddTriangle(int a, int b, int c)
            {
                var up = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]).y >= 0f;
                triangles.Add(a);
                triangles.Add(up ? b : c);
                triangles.Add(up ? c : b);
            }
        }
    }
}
