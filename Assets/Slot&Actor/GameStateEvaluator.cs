using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace CardGame
{
    public sealed class GameStateEvaluator
    {
        private const string ProfileFolder = "AI/Evaluators";
        public const string DefaultProfile = "Aggro";
        private readonly SideWeights own;
        private readonly SideWeights opponent;

        private GameStateEvaluator(Dictionary<string, double> weights)
        {
            own = new SideWeights(weights, "own");
            opponent = new SideWeights(weights, "opponent");
            if (weights.Count != 0)
                throw new FormatException($"Unknown evaluation weights ({string.Join(", ", weights.Keys)}).");
        }

        public static string[] GetProfileNames() => Resources.LoadAll<TextAsset>(ProfileFolder)
            .Select(asset => asset.name).OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray();

        public static GameStateEvaluator Load(string profile = DefaultProfile)
        {
            string path = $"{ProfileFolder}/{profile}";
            TextAsset configuration = Resources.Load<TextAsset>(path);
            if (configuration == null)
                throw new InvalidOperationException($"Missing evaluator configuration Resources/{path}.yaml.");

            try
            {
                return FromYaml(configuration.text);
            }
            catch (FormatException error)
            {
                throw new FormatException($"Invalid evaluator configuration Resources/{path}.yaml. {error.Message}", error);
            }
        }

        /// <summary>Reads a flat YAML mapping of weight names to plain numbers.</summary>
        public static GameStateEvaluator FromYaml(string yaml)
        {
            if (yaml == null) throw new ArgumentNullException(nameof(yaml));

            Dictionary<string, double> weights = new(StringComparer.Ordinal);
            using StringReader reader = new(yaml.TrimStart('\uFEFF'));
            int lineNumber = 0;
            for (string line = reader.ReadLine(); line != null; line = reader.ReadLine())
            {
                lineNumber++;
                int comment = line.IndexOf('#');
                if (comment == 0 || (comment > 0 && char.IsWhiteSpace(line[comment - 1])))
                    line = line[..comment];
                if (string.IsNullOrWhiteSpace(line)) continue;

                int separator = line.IndexOf(':');
                if (separator <= 0) throw new FormatException($"Expected a weight name and value on line {lineNumber}.");
                string key = line[..separator].Trim();
                string number = line[(separator + 1)..].Trim();
                if (!float.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                    || float.IsNaN(value) || float.IsInfinity(value))
                    throw new FormatException($"Expected a finite number for '{key}' on line {lineNumber}.");
                if (!weights.TryAdd(key, value))
                    throw new FormatException($"Duplicate weight '{key}' on line {lineNumber}.");
            }

            return new GameStateEvaluator(weights);
        }

        /// <summary>A higher score is better for the player whose perspective the state uses.</summary>
        public double Evaluate(GameState state)
        {
            if (state.OwnHealth <= 0) return state.OpponentHealth <= 0 ? 0 : double.NegativeInfinity;
            if (state.OpponentHealth <= 0) return double.PositiveInfinity;

            double score = own.HeroHealth * state.OwnHealth - opponent.HeroHealth * state.OpponentHealth
                + own.HandSize * state.Hand.Count - opponent.HandSize * state.OpponentHandSize;
            foreach (GameState.MinionState minion in state.Minions)
            {
                if (minion.Owner == state.Player)
                    score += own.MinionHealth * minion.Health + own.MinionAttack * minion.Attack;
                else
                    score -= opponent.MinionHealth * minion.Health + opponent.MinionAttack * minion.Attack;
            }
            return score;
        }

        private readonly struct SideWeights
        {
            public readonly double HeroHealth, HandSize, MinionHealth, MinionAttack;

            public SideWeights(Dictionary<string, double> weights, string side)
            {
                HeroHealth = TakeWeight(weights, $"{side}_hero_health");
                HandSize = TakeWeight(weights, $"{side}_hand_size");
                MinionHealth = TakeWeight(weights, $"{side}_minion_health");
                MinionAttack = TakeWeight(weights, $"{side}_minion_attack");
            }

            private static double TakeWeight(Dictionary<string, double> weights, string key)
            {
                if (!weights.Remove(key, out double value))
                    throw new FormatException($"Missing evaluation weight '{key}'.");
                return value;
            }
        }
    }
}
