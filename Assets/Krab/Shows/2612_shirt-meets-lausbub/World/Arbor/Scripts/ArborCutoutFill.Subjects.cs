using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    // 静 scattered (ばらばら): the subjects in the still picture, one by one. On every 静 and ずらす the pass copies
    // the ids, they are read back, and the biggest chosen subjects (up to MaxSubjects) are kept with their place on
    // the screen; the shader moves each by its own offset, the smaller in front. Smaller ones stay where they were.
    public sealed partial class ArborCutoutFill
    {
        private const int MaxSubjects = 64;
        private const int IdCount = 65536;

        private static readonly int StillSubjectsId = Shader.PropertyToID("_StillSubjects");
        private static readonly int StillBoxesId = Shader.PropertyToID("_StillBoxes");

        private readonly Vector4[] _subjectShader = new Vector4[MaxSubjects];
        private readonly Vector4[] _boxShader = new Vector4[MaxSubjects];
        private readonly int[] _found = new int[MaxSubjects];
        private readonly RectInt[] _foundBoxes = new RectInt[MaxSubjects];
        private int _foundCount;

        // Per id while counting: pixels, then the box.
        private readonly int[] _pixels = new int[IdCount];
        private readonly int[] _minX = new int[IdCount];
        private readonly int[] _minY = new int[IdCount];
        private readonly int[] _maxX = new int[IdCount];
        private readonly int[] _maxY = new int[IdCount];

        private RTHandle _capture;
        private bool _wantCapture;
        private bool _reading;
        private int _readVersion;
        private int _foundVersion = -1;
        private int _foundSignature;

        private bool IsScattered => IsStill && _still.Scattered;

        // Called each Update: asks for the ids when the picture or the choice changed, then reads them back.
        private void UpdateSubjects()
        {
            if (!IsScattered || _pass == null) return;

            if (_wantCapture && _pass.Captured)
            {
                _wantCapture = false;
                _reading = true;
                var size = _pass.Size;
                var version = _still.Version;
                var signature = Signature();
                AsyncGPUReadback.Request(_capture.rt, 0,
                    request => OnIdsRead(request, size, version, signature));
                return;
            }

            if (_reading || _wantCapture) return;
            if (_foundVersion == _still.Version && _foundSignature == Signature()) return;

            var target = _pass.Size;
            if (target.x <= 0 || target.y <= 0) return;

            if (_capture == null || _capture.rt.width != target.x || _capture.rt.height != target.y)
            {
                _capture?.Release();
                _capture = RTHandles.Alloc(target.x, target.y, colorFormat: GraphicsFormat.R16_UNorm,
                    filterMode: FilterMode.Point, name: "Arbor Still Ids");
            }

            _wantCapture = true;
        }

        private void ReleaseSubjects()
        {
            _capture?.Release();
            _capture = null;
        }

        private void OnIdsRead(AsyncGPUReadbackRequest request, Vector2Int size, int version, int signature)
        {
            _reading = false;
            if (request.hasError || !this) return;

            Find(request.GetData<ushort>(), size);
            _foundVersion = version;
            _foundSignature = signature;
        }

        // Each chosen id's pixels and box, then the biggest MaxSubjects of them, biggest first.
        private void Find(NativeArray<ushort> ids, Vector2Int size)
        {
            Array.Clear(_pixels, 0, IdCount);
            for (int y = 0, index = 0; y < size.y; y++)
            {
                for (var x = 0; x < size.x; x++, index++)
                {
                    int id = ids[index];
                    if (id == 0) continue;

                    if (_pixels[id]++ == 0)
                    {
                        _minX[id] = _maxX[id] = x;
                        _minY[id] = _maxY[id] = y;
                        continue;
                    }

                    if (x < _minX[id]) _minX[id] = x;
                    if (x > _maxX[id]) _maxX[id] = x;
                    if (y < _minY[id]) _minY[id] = y;
                    if (y > _maxY[id]) _maxY[id] = y;
                }
            }

            _foundCount = 0;
            for (var id = 1; id < IdCount; id++)
            {
                if (_pixels[id] == 0 || !IsChosen(id)) continue;

                // Insertion into the list, kept biggest first.
                var at = _foundCount;
                while (at > 0 && _pixels[_found[at - 1]] < _pixels[id]) at--;
                if (at >= MaxSubjects) continue;

                var last = Mathf.Min(_foundCount, MaxSubjects - 1);
                for (var i = last; i > at; i--)
                {
                    _found[i] = _found[i - 1];
                    _foundBoxes[i] = _foundBoxes[i - 1];
                }

                _found[at] = id;
                _foundBoxes[at] = new RectInt(_minX[id], _minY[id], _maxX[id] - _minX[id] + 1, _maxY[id] - _minY[id] + 1);
                _foundCount = Mathf.Min(_foundCount + 1, MaxSubjects);
            }
        }

        // As the shader: the kind is on, and the share picks it (the same integer hash on both sides).
        private bool IsChosen(int id)
        {
            var kind = WorldCutoutIds.KindOf(id);
            if (kind == WorldCutoutKind.None || !_kinds[(int)kind - 1].On.Get()) return false;

            return PickValue(id, _pick) < _share.Get();
        }

        private static float PickValue(int id, int pick)
        {
            unchecked
            {
                var x = (uint)id * 9781u + (uint)pick * 6271u;
                x ^= x >> 16;
                x *= 0x7feb352du;
                x ^= x >> 15;
                x *= 0x846ca68bu;
                x ^= x >> 16;
                return (x & 0xFFFFFF) / 16777216f;
            }
        }

        // What the choice depends on, to look again when it changes.
        private int Signature()
        {
            var signature = _pick * 31 + Mathf.RoundToInt(_share.Get() * 1000f);
            foreach (var kind in _kinds) signature = signature * 2 + (kind.On.Get() ? 1 : 0);
            return signature;
        }

        // Each found subject with its offset in pixels (x right, y as the id texture's rows), and its box.
        private Vector4 ApplySubjects()
        {
            var size = _pass != null ? _pass.Size : Vector2Int.one;
            var count = IsScattered && _foundVersion >= 0 ? _foundCount : 0;
            for (var i = 0; i < MaxSubjects; i++)
            {
                if (i >= count)
                {
                    _subjectShader[i] = Vector4.zero;
                    _boxShader[i] = Vector4.zero;
                    continue;
                }

                var offset = _still.OffsetOf(_found[i]);
                _subjectShader[i] = new Vector4(_found[i], Mathf.Round(offset.x * size.x), Mathf.Round(offset.y * size.y),
                    0f);
                var box = _foundBoxes[i];
                _boxShader[i] = new Vector4(box.xMin, box.yMin, box.xMax, box.yMax);
            }

            _material.SetVectorArray(StillSubjectsId, _subjectShader);
            _material.SetVectorArray(StillBoxesId, _boxShader);
            return new Vector4(count, 0f, 0f, 0f);
        }
    }
}
