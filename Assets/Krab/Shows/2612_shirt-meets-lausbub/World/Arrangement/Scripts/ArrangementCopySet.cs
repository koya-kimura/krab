using System;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor.Forest;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor.Fauna;
using Krab.Shows.ShirtMeetsLausbub.World.Lake;
using Krab.Shows.ShirtMeetsLausbub.World.Skyline;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arrangement
{
    /// <summary>
    /// One set of copies of every kind (cars, small things, sea life, buildings, trees, animals) with materials of
    /// its own, so one set can be drawn held in front of the camera while another stands in the world. Ids from the
    /// given base, a range of each kind in that order.
    /// </summary>
    internal sealed class ArrangementCopySet : IDisposable
    {
        private static readonly int LookId = Shader.PropertyToID("_ArrangementLook");
        private static readonly int LensId = Shader.PropertyToID("_ArrangementLens");

        private readonly Material _pieceMaterial;
        private readonly Material _lifeMaterial;
        private readonly Material _buildingMaterial;

        public ArrangementCopySet(Shader piece, Shader life, Shader building, ArborForest forest, ArborFauna fauna,
            int idBase, int idRange)
        {
            _pieceMaterial = new Material(piece) { hideFlags = HideFlags.HideAndDontSave };
            _lifeMaterial = new Material(life) { hideFlags = HideFlags.HideAndDontSave };
            _buildingMaterial = new Material(building) { hideFlags = HideFlags.HideAndDontSave };
            Vehicles = new PieceCopies(_pieceMaterial, idBase);
            Pieces = new PieceCopies(_pieceMaterial, idBase + idRange);
            Life = new LifeCopies(_lifeMaterial, idBase + idRange * 2);
            Buildings = new BuildingCopies(_buildingMaterial, idBase + idRange * 3);
            if (forest) Trees = new ArborForest.Copies(forest, idBase + idRange * 4);
            if (fauna) Animals = new ArborFauna.Copies(fauna, idBase + idRange * 5);
        }

        public PieceCopies Vehicles { get; }
        public PieceCopies Pieces { get; }
        public LifeCopies Life { get; }
        public BuildingCopies Buildings { get; }
        public ArborForest.Copies Trees { get; }
        public ArborFauna.Copies Animals { get; }

        public void Clear()
        {
            Vehicles.Clear();
            Pieces.Clear();
            Life.Clear();
            Buildings.Clear();
            Trees?.Clear();
            Animals?.Clear();
        }

        /// <param name="look">x: the camera's light's share (1 held), y: how far faded (WorldOverlay.hlsl).</param>
        /// <param name="lens">The held lens's share (1 held, 0 the camera's own).</param>
        public void Draw(Camera camera, int layer, Bounds bounds, Vector4 look, float lens, SkylineCity city,
            LakeWater lake)
        {
            if (city)
            {
                city.ApplyLook(_pieceMaterial);
                city.ApplyLook(_buildingMaterial);
            }

            if (lake) lake.ApplyLook(_lifeMaterial);
            _pieceMaterial.SetVector(LookId, look);
            _lifeMaterial.SetVector(LookId, look);
            _buildingMaterial.SetVector(LookId, look);
            var lensShare = new Vector4(lens, 0f, 0f, 0f);
            _pieceMaterial.SetVector(LensId, lensShare);
            _lifeMaterial.SetVector(LensId, lensShare);
            _buildingMaterial.SetVector(LensId, lensShare);
            if (Trees != null)
            {
                Trees.Look = look;
                Trees.Lens = lens;
            }

            if (Animals != null)
            {
                Animals.Look = look;
                Animals.Lens = lens;
            }
            Vehicles.Draw(camera, layer, bounds);
            Pieces.Draw(camera, layer, bounds);
            Life.Draw(camera, layer, bounds);
            Buildings.Draw(camera, layer, bounds);
            Trees?.Draw(camera, layer, bounds);
            Animals?.Draw(camera, layer, bounds);
        }

        public void DrawIds(RasterCommandBuffer commands)
        {
            Vehicles.DrawIds(commands);
            Pieces.DrawIds(commands);
            Life.DrawIds(commands);
            Buildings.DrawIds(commands);
            Trees?.DrawIds(commands);
            Animals?.DrawIds(commands);
        }

        public void Dispose()
        {
            Vehicles.Dispose();
            Pieces.Dispose();
            Life.Dispose();
            Buildings.Dispose();
            Trees?.Dispose();
            Animals?.Dispose();
            Object.Destroy(_pieceMaterial);
            Object.Destroy(_lifeMaterial);
            Object.Destroy(_buildingMaterial);
        }
    }
}
