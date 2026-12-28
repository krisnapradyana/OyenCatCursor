using System;
using System.Drawing;
using System.Numerics;

namespace Oyen;

/// A hole in the desktop with a rim of wound yarn. Positions are ground coordinates (see CatBrain).
public sealed class Portal
{
    public const float Radius = 1.12f, Flat = 0.46f; // cat units; height of the ellipse compared to its width
    const float OpenTime = 0.13f, CloseTime = 0.13f, SparkTime = 0.30f;

    public Vector2 Position;
    float _age = 100, _closing = 100;

    public Vector2 ScreenPosition => new(Position.X, Position.Y * CatBrain.GroundY);
    public bool Visible => _closing < CloseTime + SparkTime;
    public float Spin => _age * 5.5f;

    /// 0 = shut, 1 = open. Swings slightly past 1 while opening.
    public float Open
    {
        get
        {
            float t = Math.Clamp(_age / OpenTime, 0, 1), k = t - 1;
            float open = 1 + 2.4f * k * k * k + 1.4f * k * k;
            float shut = Math.Clamp(_closing / CloseTime, 0, 1);
            return MathF.Max(0, open * (1 - shut * shut));
        }
    }

    /// 0 to 1 while sparks fly after closing, otherwise -1.
    public float Sparks => _closing > CloseTime * 0.6f && Visible ? (_closing - CloseTime * 0.6f) / (SparkTime + CloseTime * 0.4f) : -1;

    public void Start(Vector2 at) { Position = at; _age = 0; _closing = -100; }
    public void Close() { if (_closing < 0) _closing = 0; }
    public void Step(float dt) { _age += dt; if (_closing >= 0) _closing += dt; }
}

public static class PortalPainter
{
    public const float CanvasUnits = 3.6f, OriginY = 0.60f;
    static readonly Tint Paper = new(Color.FromArgb(255, 249, 238)), Coral = new(Color.FromArgb(222, 92, 102)), Dark = new(Color.FromArgb(184, 62, 78)), Light = new(Color.FromArgb(240, 132, 138)),
        Inside = new(Color.FromArgb(52, 34, 62)), Swirl = new(Color.FromArgb(104, 70, 116)), Gold = new(Color.FromArgb(250, 196, 60));

    public static void Paint(Canvas canvas, Portal portal, float scale, float cx, float cy)
    {
        float open = portal.Open, rx = Portal.Radius * open * scale, ry = rx * Portal.Flat, spin = portal.Spin;
        if (rx > 0.05f * scale)
        {
            void Ring(Tint tint, float grow) => canvas.Ellipse(tint, cx, cy, rx + grow * scale, ry + grow * 0.7f * scale);
            Ring(Paper, 0.26f); Ring(Coral, 0.17f); Ring(Inside, 0);
            for (int arm = 0; arm < 3; arm++)
            {
                float px = 0, py = 0;
                for (int i = 0; i < 12; i++)
                {
                    float a = spin + arm * 2.094f + i * 0.20f, k = 0.12f + i * 0.066f;
                    float x = cx + MathF.Cos(a) * rx * k, y = cy + MathF.Sin(a) * ry * k;
                    if (i > 0) canvas.Capsule(Swirl, px, py, 0.036f * scale, x, y, 0.036f * scale);
                    px = x; py = y;
                }
            }
            // Wound yarn: short slanted strands all round the rim.
            for (int i = 0; i < 30; i++)
            {
                float a = i * MathF.Tau / 30 + spin * 0.4f, b = a + 0.10f;
                canvas.Capsule(i % 2 == 0 ? Dark : Light, cx + MathF.Cos(a) * (rx + 0.03f * scale), cy + MathF.Sin(a) * (ry + 0.03f * scale), 0.028f * scale,
                    cx + MathF.Cos(b) * (rx + 0.16f * scale), cy + MathF.Sin(b) * (ry + 0.115f * scale), 0.028f * scale);
            }
        }
        float t = portal.Sparks;
        if (t < 0) return;
        for (int i = 0; i < 7; i++)
        {
            float a = i * 0.9f + 0.2f, d = (0.45f + 0.75f * t) * scale, r = 0.12f * (1 - t) * scale;
            if (r < 0.3f) continue;
            float x = cx + MathF.Cos(a) * d, y = cy + MathF.Sin(a) * d * 0.5f - 0.45f * t * scale;
            canvas.Circle(Paper, x, y, r + 0.05f * scale);
            canvas.Circle(i % 2 == 0 ? Coral : Gold, x, y, r);
        }
    }
}
