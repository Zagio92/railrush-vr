using System;
using UnityEngine;

namespace RailRush.Track
{
    public static partial class TrackScenery
    {
        const int MaxTufts = 9000;

        /// <summary>
        /// Matas de hierba en los huecos de césped: a manchas (más densas en unas zonas que en otras), lejos de la pista,
        /// la grava y los decorados. <paramref name="ground"/> da la altura del suelo (null = tablero plano).
        /// </summary>
        static void BuildGrass(Context ctx, Func<Vector2, float> ground, GrassField.Palette? palette = null, Func<Vector2, bool> allowed = null)
        {
            if (ctx.Root == null || !GrassField.Available) return;
            var field = GrassField.Create(ctx.Root, palette ?? GrassField.Palette.Green);
            float ox = ctx.Range(0f, 100f), oz = ctx.Range(0f, 100f);
            const float spacing = 0.034f;
            for (float x = ctx.Area.xMin + 0.02f; x < ctx.Area.xMax - 0.02f; x += spacing)
            for (float z = ctx.Area.yMin + 0.02f; z < ctx.Area.yMax - 0.02f; z += spacing)
            {
                if (field.Count >= MaxTufts) return;
                var p = new Vector2(x + ctx.Range(-0.014f, 0.014f), z + ctx.Range(-0.014f, 0.014f));
                // Manchas: unas zonas muy pobladas, otras peladas.
                float patch = Mathf.PerlinNoise(ox + p.x * 3.2f, oz + p.y * 3.2f);
                if (ctx.Rng.NextDouble() > Mathf.Clamp01((patch - 0.38f) * 2.2f)) continue;
                if (ctx.Clearance(p, 0.3f) < EdgeHalf + 0.02f) continue;
                if (!ctx.GrassAllowed(p)) continue;
                if (allowed != null && !allowed(p)) continue;
                float y = ground != null ? ground(p) - 0.0015f : 0f;
                // Mezcla: matas de bermuda con textura y de hojas rectas, alguna espiga y algún tallo alto.
                double r = ctx.Rng.NextDouble();
                int model = r < 0.45 ? GrassField.Bermuda : r < 0.85 ? GrassField.Straight : r < 0.94 ? GrassField.Spike : GrassField.BermudaStems;
                float h = model == GrassField.Spike ? ctx.Range(0.016f, 0.026f)
                        : model == GrassField.BermudaStems ? ctx.Range(0.018f, 0.03f)
                        : model == GrassField.Bermuda ? ctx.Range(0.010f, 0.02f)
                        : ctx.Range(0.009f, 0.018f);
                int tone = Mathf.Clamp((int)(Mathf.PerlinNoise(oz + p.x * 7f, ox + p.y * 7f) * 3.2f + ctx.Range(-0.4f, 0.4f)), 0, 2);
                field.Add(new Vector3(p.x, y, p.y), h, ctx.Range(0f, 360f), model, tone);
            }
        }
    }
}
