using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Krab.Shows.ShirtMeetsLausbub.World
{
    /// <summary>
    /// Something the cutout can cut from the world camera's frame: draws its subjects' ids (one 16-bit id per
    /// subject, in 1/65535 steps, 0 = nothing) with the camera's depth into the bound target, inside the camera's
    /// render graph after the opaques. Ids come from <see cref="WorldCutoutIds"/>.
    /// </summary>
    public interface IWorldCutoutSubjects
    {
        void DrawIds(RasterCommandBuffer commands);
    }

    /// <summary>
    /// Id ranges of the cutout subjects. Small subjects (below <see cref="Scenery"/>) are cut only when wholly in the
    /// frame; scenery (buildings, trees) may run off it, cut straight like a photograph's edge.
    /// </summary>
    public static class WorldCutoutIds
    {
        /// <summary>Animals: index + 1.</summary>
        public const int Animals = 0;

        /// <summary>Fish, rocks, coral and seaweed of the sea: Sea + index + 1.</summary>
        public const int Sea = 10000;

        /// <summary>Cars and buses: Vehicles + index + 1.</summary>
        public const int Vehicles = 14000;

        /// <summary>Buckets and stools of the bathhouse: Bath + index + 1.</summary>
        public const int Bath = 16000;

        /// <summary>From here on, subjects may be cut by the frame.</summary>
        public const int Scenery = 20000;

        /// <summary>City buildings: Buildings + building (1-based); set in the SkylineBuilding shader.</summary>
        public const int Buildings = 20000;

        /// <summary>Trees: Trees + instance + 1; set in the ArborTube and ArborLeaf shaders.</summary>
        public const int Trees = 40000;

        /// <summary>
        /// WorldArrangement's copies, whatever they are: Arranged + a range of each kind's (cars, small things, sea
        /// life, buildings, trees, animals) + index + 1. Held in front of the camera, they make the front layer.
        /// </summary>
        public const int Arranged = 60000;

        /// <summary>WorldArrangement's copies dropped and still falling: the front layer too, until they land.</summary>
        public const int Falling = 62400;

        /// <summary>
        /// WorldArrangement's copies dropped and landed, things of the world now: always in the subject layer (up to
        /// 65535, the largest id the 16-bit ids hold).
        /// </summary>
        public const int Dropped = 64000;

        /// <summary>
        /// The spotlights' bar and heads (WorldSpotlights), all one id: the effects leave them as drawn, in front of
        /// held frames and the shapes. Drawn with this as the base, every piece's id saturates to it.
        /// </summary>
        public const int Rig = 65535;

        public static bool IsScenery(int id) => id >= Scenery;

        public static WorldCutoutKind KindOf(int id) =>
            id <= Animals ? WorldCutoutKind.None
            : id < Sea ? WorldCutoutKind.Animal
            : id < Vehicles ? WorldCutoutKind.SeaLife
            : id < Bath ? WorldCutoutKind.Vehicle
            : id < Scenery ? WorldCutoutKind.BathPiece
            : id < Trees ? WorldCutoutKind.Building
            : id < Arranged ? WorldCutoutKind.Tree
            : WorldCutoutKind.Arranged;

        /// <summary>The largest count of a range starting at start, so its ids stay below next.</summary>
        public static int Capacity(int start, int next) => next - start - 1;
    }

    /// <summary>What a cutout id shows, by its range in <see cref="WorldCutoutIds"/>.</summary>
    public enum WorldCutoutKind
    {
        None,
        Animal,
        SeaLife,
        Vehicle,
        BathPiece,
        Building,
        Tree,
        Arranged
    }

    /// <summary>Finding and drawing the cutout subjects of a camera.</summary>
    public static class WorldCutoutSubjects
    {
        /// <summary>The subjects on the camera's GameObject, then the extra ones (null or repeated ones skipped).</summary>
        public static List<IWorldCutoutSubjects> Find(GameObject camera, params Object[] extra)
        {
            var subjects = new List<IWorldCutoutSubjects>(camera.GetComponents<IWorldCutoutSubjects>());
            foreach (var candidate in extra)
            {
                if (candidate && candidate is IWorldCutoutSubjects subject && !subjects.Contains(subject))
                    subjects.Add(subject);
            }

            return subjects;
        }

        /// <summary>Draws the ids of every enabled subject (a world switched off by its zone draws nothing).</summary>
        public static void DrawIds(IReadOnlyList<IWorldCutoutSubjects> subjects, RasterCommandBuffer commands)
        {
            if (subjects == null) return;

            foreach (var subject in subjects)
            {
                if (subject is Behaviour behaviour && (!behaviour || !behaviour.isActiveAndEnabled)) continue;

                subject.DrawIds(commands);
            }
        }
    }
}
