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
        private static readonly int OverlayDepthId = Shader.PropertyToID("_OverlayDepth");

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

        /// <param name="overlayDepth">Held in front (WorldOverlay.hlsl), or zero where they are in the world.</param>
        public void Draw(Camera camera, int layer, Bounds bounds, Vector4 overlayDepth, SkylineCity city,
            LakeWater lake)
        {
            if (city)
            {
                city.ApplyLook(_pieceMaterial);
                city.ApplyLook(_buildingMaterial);
            }

            if (lake) lake.ApplyLook(_lifeMaterial);
            _pieceMaterial.SetVector(OverlayDepthId, overlayDepth);
            _lifeMaterial.SetVector(OverlayDepthId, overlayDepth);
            _buildingMaterial.SetVector(OverlayDepthId, overlayDepth);
            if (Trees != null) Trees.OverlayDepth = overlayDepth;
            if (Animals != null) Animals.OverlayDepth = overlayDepth;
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
