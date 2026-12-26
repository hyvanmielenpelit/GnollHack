using SkiaSharp;
using System;
using System.Diagnostics;
using System.Threading;

#if GNH_MAUI
using GnollHackX;

namespace GnollHackM
#else
namespace GnollHackX.Pages.Game
#endif
{
    /* The effects for the hero's health. On the health orb, unless the player turns it off: for damage and lost levels, the glass flashes; for critical health and
       deadly conditions, the rim and a glow around the orb breathe in the danger's color. At the map's edges, if the player's settings
       say so: a glow that does both. Look Mode's glow is drawn in the same way. */
    public partial class GamePage
    {
        private readonly object _damageFlashLock = new object();
        private readonly GHDamageFlash _damageFlash = new GHDamageFlash();  /* guarded by _damageFlashLock */

        /* Paint thread only */
        private GHGlowCycle _orbGlow = new GHGlowCycle();
        private GHGlowCycle _edgeGlow = new GHGlowCycle();  /* the orb's own when all dangers glow at the edges, so that both stay in step */
        private GHGame _healthEffectsGame = null;
        private float _localDamageFlash = 0f;
        private float _localDamageFlashTint = 0f;
        private bool _orbEffectsPrepared = false;
        private readonly SKPaint _orbGlowPaint = new SKPaint();
        private SKShader _orbGlowShader = null;     /* white, around an orb of radius 1 at the origin */
        private SKColorFilter _orbGlowFilter = null;
        private uint _orbGlowFilterColor = 0;
        private bool _edgeGlowPrepared = false;
        private readonly SKPaint _edgeGlowPaint = new SKPaint();
        private SKVertices _edgeGlowVertices = null;    /* white */
        private SKShader _edgeGlowShader = null;
        private uint _edgeGlowShaderColor = 0;
        private SKShader _lookModeGlowShader = null;
        private float _edgeGlowWidth = 0f;
        private float _edgeGlowHeight = 0f;

        /* What is drawn on an orb besides its liquid. The colors are 0xRRGGBB, and an opacity of 0 leaves the part out. */
        private struct OrbEffects
        {
            public uint RimColor;
            public float RimOpacity;
            public uint GlowColor;
            public float GlowOpacity;
            public uint GlassColor;
            public float GlassOpacity;
        }

        /* Real time, so that neither the map frame rate, the animation speed nor the replay speed changes how often the
           orb can flash */
        private static double HealthEffectsNow { get { return (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency; } }

        public void DisplayDamageFlash(DisplayDamageFlashData data)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame == null)
                return;

            int maximum;
            lock (curGame.StatusFieldLock)
            {
                if (!int.TryParse(curGame.StatusFields[(int)NhStatusFields.BL_HPMAX].Text, out maximum))
                    maximum = 0;
            }
            /* A deadly hit counts as all hit points, and an unknown maximum as what the hero had before the hit */
            maximum = Math.Max(maximum, data.hit_points_left + data.damage);
            double share = data.hit_points_left <= 0 ? 1.0 : (double)data.damage / maximum;
            lock (_damageFlashLock)
            {
                double now = HealthEffectsNow;
                if (data.levels_lost > 0)
                    _damageFlash.AddLevelLoss(data.levels_lost, now);
                else
                    _damageFlash.AddDamage(share, now);
            }
        }

        /* Call once a frame, after the game's data has been copied and before the effects are drawn */
        private void UpdateHealthEffects(GHGame curGame)
        {
            double now = HealthEffectsNow;
            bool newGame = !ReferenceEquals(curGame, _healthEffectsGame);
            _healthEffectsGame = curGame;
            if (newGame)
            {
                _orbGlow = new GHGlowCycle();
                _edgeGlow = _orbGlow;
            }

            bool lockTaken = false;
            try
            {
                Monitor.TryEnter(_damageFlashLock, ref lockTaken);
                if (lockTaken)
                {
                    if (newGame)
                        _damageFlash.Clear();
                    _localDamageFlash = _damageFlash.Update(now);
                    _localDamageFlashTint = _damageFlash.Tint;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_damageFlashLock);
            }

            int hitPoints, maximum;
            if (!int.TryParse(_localStatusFields[(int)NhStatusFields.BL_HP].Text, out hitPoints)
                || !int.TryParse(_localStatusFields[(int)NhStatusFields.BL_HPMAX].Text, out maximum))
            {
                hitPoints = 0;
                maximum = 0;
            }
            ulong conditions = _local_u_condition_bits; /* the condition icons' source, which replays keep current */
            bool critical = (_local_u_status_bits & (1UL << (int)game_ui_status_mark_types.STATUS_MARK_CRITICAL_HP)) != 0;
            float criticalHealthLevel = critical && hitPoints > 0 ? GHHealthEffects.GetCriticalHealthLevel(hitPoints, maximum) : 0f;
            _orbGlow.Update(GHHealthEffects.GetPhases(criticalHealthLevel, conditions, hitPoints > 0), criticalHealthLevel, conditions, now);
            if (CriticalHealthGlow && CriticalStatusGlow)
                _edgeGlow = _orbGlow;
            else
            {
                if (ReferenceEquals(_edgeGlow, _orbGlow))
                    _edgeGlow = new GHGlowCycle();
                int phases = GHHealthEffects.GetPhases(CriticalHealthGlow ? criticalHealthLevel : 0f, conditions, hitPoints > 0 && CriticalStatusGlow);
                _edgeGlow.Update(phases, criticalHealthLevel, conditions, now);
            }
        }

        private OrbEffects GetHealthOrbEffects()
        {
            OrbEffects effects = new OrbEffects();
            if (!ShowOrbEffects)
                return effects;
            effects.RimColor = _orbGlow.Color;
            effects.RimOpacity = _orbGlow.Opacity;
            effects.GlowColor = _orbGlow.Color;
            effects.GlowOpacity = GHHealthEffects.GetOuterGlowOpacity(_orbGlow.Opacity);
            effects.GlassColor = GHHealthEffects.GetFlashColor(_localDamageFlashTint);
            effects.GlassOpacity = _localDamageFlash * GHHealthEffects.GlassFlashOpacity;

            /* Every part is drawn once, too faint to see, so that the graphics card's programs are ready before the first hit */
            if (!_orbEffectsPrepared)
            {
                const float faint = 1f / 255f;
                _orbEffectsPrepared = true;
                effects.RimOpacity = Math.Max(effects.RimOpacity, faint);
                effects.GlowOpacity = Math.Max(effects.GlowOpacity, faint);
                effects.GlassOpacity = Math.Max(effects.GlassOpacity, faint);
            }
            return effects;
        }

        /* Turns gray artwork into a color. The gain is the brightness of the color for white artwork, the opacity its share against
           the original gray, and alpha what the artwork's own opacity is multiplied by. */
        private static SKColorFilter CreateDyeFilter(uint color, float opacity, float gain, float alpha)
        {
            float gray = (1f - opacity) / 3f;
            float dye = opacity * gain / (3f * 255f);
            float red = gray + dye * ((color >> 16) & 0xFF);
            float green = gray + dye * ((color >> 8) & 0xFF);
            float blue = gray + dye * (color & 0xFF);
            return SKColorFilter.CreateColorMatrix(new float[]
            {
                red, red, red, 0f, 0f,
                green, green, green, 0f, 0f,
                blue, blue, blue, 0f, 0f,
                0f, 0f, 0f, alpha, 0f
            });
        }

        /* Turns the gray ball into colored glass. The shading is the share of the ball's light and shadow that it keeps. */
        private static SKColorFilter CreateGlassFilter(uint color, float opacity, float shading)
        {
            float red = ((color >> 16) & 0xFF) / 255f, green = ((color >> 8) & 0xFF) / 255f, blue = (color & 0xFF) / 255f;
            /* The even part comes from the artwork's opacity, which is the same with every version of SkiaSharp, unlike an offset's unit */
            return SKColorFilter.CreateColorMatrix(new float[]
            {
                red * shading, 0f, 0f, red * (1f - shading), 0f,
                0f, green * shading, 0f, green * (1f - shading), 0f,
                0f, 0f, blue * shading, blue * (1f - shading), 0f,
                0f, 0f, 0f, opacity, 0f
            });
        }

        /* A soft ring around an orb. It starts under the rim, so that it does not show through the orb. */
        private void DrawOrbGlow(SKCanvas canvas, SKRect orb, uint color, float opacity)
        {
            const float inner = 0.93f, outer = GHHealthEffects.OuterGlowRadius;
            byte alpha = (byte)(255f * Math.Max(0f, Math.Min(1f, opacity)) + 0.5f);
            if (alpha == 0 || orb.Width <= 0f)
                return;
            if (_orbGlowShader == null)
            {
                _orbGlowShader = SKShader.CreateRadialGradient(new SKPoint(0f, 0f), outer,
                    new SKColor[] { SKColors.White, SKColors.White, SKColors.White.WithAlpha(90), SKColors.White.WithAlpha(0) },
                    new float[] { 0f, 0.70f, 0.84f, 1f }, SKShaderTileMode.Clamp);
                _orbGlowPaint.Shader = _orbGlowShader;
                _orbGlowPaint.IsAntialias = true;
                _orbGlowPaint.IsDither = true;
                _orbGlowPaint.Style = SKPaintStyle.Stroke;
                _orbGlowPaint.StrokeWidth = outer - inner;
            }
            if (_orbGlowFilter == null || _orbGlowFilterColor != color)
            {
                _orbGlowFilter?.Dispose();
                _orbGlowFilter = SKColorFilter.CreateBlendMode(new SKColor((byte)(color >> 16), (byte)(color >> 8), (byte)color), SKBlendMode.SrcIn);
                _orbGlowFilterColor = color;
                _orbGlowPaint.ColorFilter = _orbGlowFilter;
            }
            _orbGlowPaint.Color = SKColors.White.WithAlpha(alpha);
            canvas.Save();
            canvas.Translate(orb.MidX, orb.MidY);
            canvas.Scale(orb.Width / 2f);
            canvas.DrawCircle(0f, 0f, (outer + inner) / 2f, _orbGlowPaint);
            canvas.Restore();
        }

        /* From the lower edge of the status bar to the upper edge of the command bar, or to the bottom when no command bar is seen.
           Rounded toward the bars, which are drawn over it, so that no line of pixels between them stays free. */
        private SKRect GetEdgeGlowArea(float canvasWidth, float canvasHeight, float statusBarHeight)
        {
            float top = ClassicStatusBar ? 0f : (float)Math.Floor(statusBarHeight);
            float bottom = canvasHeight;
            if (UIGrid.ThreadSafeIsVisible && ButtonRowGrid.ThreadSafeIsVisible && ButtonRowGrid.ThreadSafeHeight > 0.0 && !GamepadCommandBarHidden)
            {
                float barTop = (float)Math.Ceiling(GetThreadSafeViewScreenRect(ButtonRowGrid).Top - GetThreadSafeViewScreenRect(MainCanvasView).Top);
                if (barTop > top && barTop < bottom)
                    bottom = barTop;
            }
            return new SKRect(0f, top, canvasWidth, bottom);
        }

        /* The glow at the map's edges for critical health and deadly conditions, and the flash for damage over it */
        private void DrawHealthEdgeGlow(SKCanvas canvas, SKRect area, bool lookMode)
        {
            uint color;
            float opacity;
            GHHealthEffects.DrawOver(_edgeGlow.Color, _edgeGlow.Opacity * GHHealthEffects.EdgeGlowOpacity * (lookMode ? GHHealthEffects.LookModeGlowFactor : 1f),
                GHHealthEffects.GetFlashColor(_localDamageFlashTint), DamageFlash ? _localDamageFlash * GHHealthEffects.EdgeFlashOpacity : 0f,
                out color, out opacity);
            if (!_edgeGlowPrepared)
            {
                /* Once too faint to see, so that the graphics card's program is ready before the first glow */
                _edgeGlowPrepared = true;
                opacity = Math.Max(opacity, 1f / 255f);
            }
            if (opacity <= 0f)
                return;
            if (_edgeGlowShader == null || _edgeGlowShaderColor != color)
            {
                _edgeGlowShader?.Dispose();
                _edgeGlowShader = CreateEdgeGlowShader(color);
                _edgeGlowShaderColor = color;
            }
            DrawEdgeGlow(canvas, area, _edgeGlowShader, opacity);
        }

        private void DrawLookModeEdgeGlow(SKCanvas canvas, SKRect area)
        {
            if (_lookModeGlowShader == null)
                _lookModeGlowShader = CreateEdgeGlowShader(GHHealthEffects.LookModeColor);
            DrawEdgeGlow(canvas, area, _lookModeGlowShader, GHHealthEffects.LookModeOpacity);
        }

        /* A single color, which every SkiaSharp version takes for vertices from a shader */
        private static SKShader CreateEdgeGlowShader(uint color)
        {
            return SKShader.CreateColor(new SKColor((byte)(color >> 16), (byte)(color >> 8), (byte)color));
        }

        private void DrawEdgeGlow(SKCanvas canvas, SKRect area, SKShader color, float opacity)
        {
            byte alpha = (byte)(255f * Math.Max(0f, Math.Min(1f, opacity)) + 0.5f);
            float band = GHHealthEffects.EdgeGlowBand * Math.Min(area.Width, area.Height);
            if (alpha == 0 || band < 1f)
                return;

            if (_edgeGlowVertices == null || _edgeGlowWidth != area.Width || _edgeGlowHeight != area.Height)
            {
                float[] points;
                byte[] opacities;
                ushort[] indices;
                GHEdgeGlowMesh.Create(area.Width, area.Height, band, out points, out opacities, out indices);
                SKPoint[] positions = new SKPoint[opacities.Length];
                SKColor[] colors = new SKColor[opacities.Length];
                int i;
                for (i = 0; i < opacities.Length; i++)
                {
                    positions[i] = new SKPoint(points[2 * i], points[2 * i + 1]);
                    colors[i] = SKColors.White.WithAlpha(opacities[i]);
                }
                _edgeGlowVertices?.Dispose();
                _edgeGlowVertices = SKVertices.CreateCopy(SKVertexMode.Triangles, positions, null, colors, indices);
                _edgeGlowWidth = area.Width;
                _edgeGlowHeight = area.Height;
            }

            _edgeGlowPaint.Shader = color;
            _edgeGlowPaint.Color = SKColors.White.WithAlpha(alpha);
            StartProfiling(GHProfilingStyle.Rect);
            canvas.Save();
            canvas.Translate(area.Left, area.Top);
            canvas.DrawVertices(_edgeGlowVertices, SKBlendMode.Modulate, _edgeGlowPaint);
            canvas.Restore();
            StopProfiling(GHProfilingStyle.Rect);
        }

        private void DisposeHealthEffects()
        {
            _edgeGlowPaint.Dispose();
            _edgeGlowVertices?.Dispose();
            _edgeGlowShader?.Dispose();
            _lookModeGlowShader?.Dispose();
            _orbGlowPaint.Dispose();
            _orbGlowFilter?.Dispose();
            _orbGlowShader?.Dispose();
        }
    }
}
