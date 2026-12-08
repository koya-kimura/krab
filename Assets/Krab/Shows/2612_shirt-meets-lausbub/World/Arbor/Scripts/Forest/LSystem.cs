using System;
using System.Collections.Generic;
using System.Text;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor.Forest
{
    /// <summary>
    /// A bracketed L-system: an axiom and rewriting rules. A symbol with several successors picks one at random
    /// each time it is rewritten (a stochastic L-system).
    /// </summary>
    public sealed class LSystem
    {
        private readonly Dictionary<char, string[]> _rules = new();

        public LSystem(string name, string axiom, float angleDegrees, int iterations,
            params (char Symbol, string[] Successors)[] rules)
        {
            Name = name;
            Axiom = axiom;
            AngleDegrees = angleDegrees;
            Iterations = iterations;
            foreach (var (symbol, successors) in rules)
                _rules[symbol] = successors;
        }

        public string Name { get; }

        public string Axiom { get; }

        public float AngleDegrees { get; }

        public int Iterations { get; }

        /// <summary>Rewrites the axiom; stops early once the string would pass <paramref name="maxLength"/>.</summary>
        public string Expand(int iterations, Random random, int maxLength)
        {
            var current = new StringBuilder(Axiom);
            var next = new StringBuilder();
            for (var i = 0; i < iterations; i++)
            {
                next.Clear();
                for (var j = 0; j < current.Length; j++)
                {
                    var symbol = current[j];
                    if (_rules.TryGetValue(symbol, out var successors))
                        next.Append(successors.Length == 1 ? successors[0] : successors[random.Next(successors.Length)]);
                    else
                        next.Append(symbol);

                    if (next.Length > maxLength) return current.ToString();
                }

                (current, next) = (next, current);
            }

            return current.ToString();
        }
    }
}
