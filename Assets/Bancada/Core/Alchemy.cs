using System;
using System.Collections.Generic;
using System.Numerics;

namespace RaizEFrasco.Core
{
    public sealed class Ingredient
    {
        public const float UngroundFraction = 0.45f;

        public readonly string Name;
        public readonly Vector2[] Path;

        public static readonly Ingredient Pimenta = Make("Pimenta-malagueta", new Vector2(2.0f, 0.5f), 11,
            (i, t) => i % 2 == 1 ? 0.22f : -0.22f);
        public static readonly Ingredient Barbatimao = Make("Barbatimão", new Vector2(-1.6f, 1.4f), 8,
            (i, t) => 0.035f * MathF.Sin(3f * MathF.PI * t));
        public static readonly Ingredient Maracuja = Make("Maracujá", new Vector2(0.6f, -1.8f), 17,
            (i, t) => 0.9f * MathF.Sin(MathF.PI * t));
        public static readonly Ingredient Embauba = Make("Embaúba", new Vector2(-2.2f, 0.2f), 16,
            (i, t) => 0.4f * MathF.Sin(2f * MathF.PI * t));

        public Ingredient(string name, Vector2[] path)
        {
            Name = name;
            Path = path;
        }

        static Ingredient Make(string name, Vector2 end, int points, Func<int, float, float> sideways)
        {
            var side = Vector2.Normalize(new Vector2(-end.Y, end.X));
            var path = new Vector2[points];
            for (int i = 1; i < points - 1; i++)
            {
                float t = i / (points - 1f);
                path[i] = end * t + side * sideways(i, t);
            }
            path[points - 1] = end;
            return new Ingredient(name, path);
        }

        /// <summary>Appends the steps this ingredient yields at the given grind (0..1).</summary>
        public void AppendSteps(float grind, List<Vector2> into)
        {
            float total = 0f;
            for (int i = 1; i < Path.Length; i++) total += Vector2.Distance(Path[i - 1], Path[i]);
            float left = total * (UngroundFraction + (1f - UngroundFraction) * Math.Clamp(grind, 0f, 1f));
            for (int i = 1; i < Path.Length && left > 1e-5f; i++)
            {
                var step = Path[i] - Path[i - 1];
                float length = step.Length();
                into.Add(length <= left ? step : step * (left / length));
                left -= length;
            }
        }
    }

    public sealed class Effect
    {
        public const float Radius = 0.6f;
        public const float DiscoveryRange = 1.6f;

        public readonly string Name;
        public readonly Vector2 Position;
        public bool Discovered { get; internal set; }

        public Effect(string name, Vector2 position, bool known)
        {
            Name = name;
            Position = position;
            Discovered = known;
        }

        public static int Stars(float distance) =>
            distance <= 0.15f ? 3 : distance <= 0.35f ? 2 : distance <= Radius ? 1 : 0;
    }

    public sealed class BrewResult
    {
        public Effect Effect; // null: nothing at this spot
        public int Stars;
    }

    public sealed class Brew
    {
        public const float Bounds = 5f;
        public const float CoolPerSecond = 0.12f;

        public readonly Effect[] Effects =
        {
            new Effect("Fogo", new Vector2(4.0f, 1.0f), true),
            new Effect("Cura", new Vector2(-2.6f, 2.2f), true),
            new Effect("Sono", new Vector2(-1.0f, -3.4f), false),
        };

        readonly List<Vector2> pending = new List<Vector2>();

        public Vector2 Position { get; private set; }
        public float Heat { get; private set; }
        /// <summary>Steps still to be stirred, relative to each other, starting at Position.</summary>
        public IReadOnlyList<Vector2> Pending => pending;

        public static Vector2 Clamp(Vector2 p) =>
            Vector2.Clamp(p, new Vector2(-Bounds, -Bounds), new Vector2(Bounds, Bounds));

        public void Add(Ingredient ingredient, float grind) => ingredient.AppendSteps(grind, pending);

        public void Stir(float distance)
        {
            while (distance > 0f && pending.Count > 0)
            {
                var step = pending[0];
                float length = step.Length();
                if (length <= distance + 1e-5f)
                {
                    pending.RemoveAt(0);
                }
                else
                {
                    var part = step * (distance / length);
                    pending[0] = step - part;
                    step = part;
                }
                distance -= length;
                Move(step);
            }
        }

        void Move(Vector2 step)
        {
            var from = Position;
            Position = Clamp(Position + step);
            var travelled = Position - from;
            float squared = travelled.LengthSquared();
            foreach (var effect in Effects)
            {
                // closest point of the whole stretch, so one big stir discovers what many small ones would
                float t = squared > 0f ? Math.Clamp(Vector2.Dot(effect.Position - from, travelled) / squared, 0f, 1f) : 0f;
                if (Vector2.Distance(from + travelled * t, effect.Position) <= Effect.DiscoveryRange) effect.Discovered = true;
            }
        }

        public Effect EffectHere(out int stars)
        {
            foreach (var effect in Effects)
            {
                stars = Effect.Stars(Vector2.Distance(Position, effect.Position));
                if (stars > 0) return effect;
            }
            stars = 0;
            return null;
        }

        /// <summary>Returns null until the heat fills up.</summary>
        public BrewResult Pump(float amount)
        {
            Heat += Math.Max(0f, amount);
            if (Heat < 1f) return null;
            var result = new BrewResult { Effect = EffectHere(out int stars), Stars = stars };
            if (result.Effect != null) Empty();
            else Heat = 0.5f;
            return result;
        }

        public void Cool(float seconds) => Heat = Math.Max(0f, Heat - CoolPerSecond * seconds);

        public void Empty()
        {
            pending.Clear();
            Position = Vector2.Zero;
            Heat = 0f;
        }
    }

    public sealed class Grinder
    {
        public const float FullTravel = 14f;

        float travel;

        public float Grind => travel / FullTravel;

        public void AddWork(float distance) => travel = Math.Min(FullTravel, travel + Math.Max(0f, distance));

        public void Reset() => travel = 0f;
    }
}
