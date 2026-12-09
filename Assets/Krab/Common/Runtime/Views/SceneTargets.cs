using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Krab.Common.Views
{
    /// <summary>Filters components injected as <c>IEnumerable&lt;T&gt;</c> down to the ones in use.</summary>
    public static class SceneTargets
    {
        /// <summary>
        /// The targets on active GameObjects. The scene container also binds inactive objects, and a component may
        /// have been destroyed since it was injected.
        /// </summary>
        public static IEnumerable<T> Active<T>(IEnumerable<T> targets) where T : class
        {
            return targets == null
                ? Enumerable.Empty<T>()
                : targets.Where(target => target is not Component component ||
                                          (component && component.gameObject.activeInHierarchy));
        }
    }
}
