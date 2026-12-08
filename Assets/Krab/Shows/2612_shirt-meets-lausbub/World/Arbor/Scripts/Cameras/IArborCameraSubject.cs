using System.Collections.Generic;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor.Cameras
{
    /// <summary>
    /// Something in the world that <see cref="ArborCameraRig"/>'s subject shots (Around, Inside, Along, Close) film:
    /// a middle, a reach from it, and the things in an order to follow (WorldArrangement's).
    /// </summary>
    public interface IArborCameraSubject
    {
        /// <summary>False while there is nothing to film; the subject shots then film the world's focus.</summary>
        bool HasSubject { get; }

        Vector3 SubjectCenter { get; }

        /// <summary>How far the things reach from the middle.</summary>
        float SubjectExtent { get; }

        /// <summary>Where each thing is, in order.</summary>
        IReadOnlyList<Vector3> SubjectPoints { get; }

        /// <summary>About how long one thing is.</summary>
        float SubjectSize { get; }
    }
}
