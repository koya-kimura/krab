using System.Collections.Generic;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// One subject cut out of a burst of shots: a few premultiplied frames to loop like stop motion (one frame is a
    /// still). Shared by the collage's slots and the pieces pasted from them; the textures go when the last one lets go.
    /// </summary>
    public sealed class ArborCutoutFlipbook
    {
        private readonly List<Frame> _frames = new();
        private int _holders;

        public ArborCutoutFlipbook(int subject)
        {
            Subject = subject;
        }

        /// <summary>The subject's id in the shots (animal index + 1, or 40000 + tree instance + 1).</summary>
        public int Subject { get; }

        public IReadOnlyList<Frame> Frames => _frames;

        public void Add(RenderTexture texture, float shotHeight)
        {
            _frames.Add(new Frame(texture, shotHeight));
        }

        public void Hold()
        {
            _holders++;
        }

        public void Let()
        {
            if (--_holders > 0) return;

            foreach (var frame in _frames)
            {
                frame.Texture.Release();
                Object.Destroy(frame.Texture);
            }

            _frames.Clear();
        }

        public readonly struct Frame
        {
            public Frame(RenderTexture texture, float shotHeight)
            {
                Texture = texture;
                ShotHeight = shotHeight;
            }

            public RenderTexture Texture { get; }

            /// <summary>The subject's height in the shot, as a fraction of the screen height.</summary>
            public float ShotHeight { get; }
        }
    }
}
