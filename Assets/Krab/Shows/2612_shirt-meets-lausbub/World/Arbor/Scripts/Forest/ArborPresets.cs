using System.Collections.Generic;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor.Forest
{
    /// <summary>Grammars from "The Algorithmic Beauty of Plants" (Prusinkiewicz &amp; Lindenmayer), leaves removed.</summary>
    public static class ArborPresets
    {
        public static IReadOnlyList<LSystem> All { get; } = new[]
        {
            // Fig. 1.25 with a trunk: three branches per node, rolled 112.5° and 157.5° apart.
            new LSystem("Ternary", "FA", 22.5f, 7,
                ('A', new[] { "[&FL!A]/////[&FL!A]///////[&FL!A]" }),
                ('F', new[] { "S/////F" }),
                ('S', new[] { "FL" }),
                ('L', new[] { string.Empty })),

            // Fig. 1.24f: a planar plant; Twist spreads it into 3D.
            new LSystem("Plant", "X", 25f, 5,
                ('X', new[] { "F+[[X]-X]-F[-X]+X" }),
                ('F', new[] { "FF" })),

            // Fig. 1.27: each F picks one of three successors.
            new LSystem("Stochastic", "F", 25.7f, 5,
                ('F', new[] { "F[+F]F[-F]F", "F[+F]F", "F[-F]F" })),

            // Fig. 1.24d: dense bush.
            new LSystem("Bush", "F", 22.5f, 4,
                ('F', new[] { "FF-[-F+F+F]+[+F-F-F]" }))
        };
    }
}
