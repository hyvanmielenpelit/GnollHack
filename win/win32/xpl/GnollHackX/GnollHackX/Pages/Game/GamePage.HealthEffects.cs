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
    /* The map effects for the hero's health: the damage flash, and the glow at the edges for critical health and deadly conditions */
    public partial class GamePage
    {
        private readonly object _damageFlashLock = new object();
        private readonly GHDamageFlash _damageFlash = new GHDamageFlash();  /* guarded by _damageFlashLock */

        /* Paint thread only */
        private GHGlowCycle _healthGlow = new GHGlowCycle();
        private readonly SKPaint _edgePaint = new SKPaint();
        private SKColorFilter _edgeTint = null;
        private uint _edgeTintColor = 0;
        /* White, with an opacity that falls to 0 over one unit and is squared: from the left side, from the top, and from the
           rounded corner at the top left. Computed for every pixel, so that a wide band has no visible steps. */
        private SKShader _edgeSideShader = null;
        private SKShader _edgeTopShader = null;
        private SKShader _edgeCornerShader = null;
        private GHGame _healthEffectsGame = null;
        private float _localDamageFlash = 0f;
        private float _localDamageFlashTint = 0f;

        /* Real time, so that neither the map frame rate, the animation speed nor the replay speed changes how often the
           screen can flash */
        private static double HealthEffectsNow { get { return (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency; } }

        public void DisplayDamageFlash(DisplayDamageFlashData data)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame == null || !DamageFlash)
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
                    _damageFlash.AddDamage(share, GHHealthEffects.GetDamageThreshold(maximum), now);
            }
        }

        private void DrawHealthEffects(SKCanvas canvas, GHGame curGame, SKRect area, bool lookMode)
        {
            double now = HealthEffectsNow;
            bool newGame = !ReferenceEquals(curGame, _healthEffectsGame);
            _healthEffectsGame = curGame;
            if (newGame)
                _healthGlow = new GHGlowCycle();

            bool lockTaken = false;
            try
            {
                Monitor.TryEnter(_damageFlashLock, ref lockTaken);
                if (lockTaken)
                {
                    if (newGame || !DamageFlash)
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
            bool critical = CriticalHealthGlow && (_local_u_status_bits & (1UL << (int)game_ui_status_mark_types.STATUS_MARK_CRITICAL_HP)) != 0;
            float criticalHealthLevel = critical && hitPoints > 0 ? GHHealthEffects.GetCriticalHealthLevel(hitPoints, maximum) : 0f;
            int phases = GHHealthEffects.GetPhases(criticalHealthLevel, conditions, hitPoints > 0 && CriticalStatusGlow);
            _healthGlow.Update(phases, criticalHealthLevel, conditions, now);

            bool visible = _healthGlow.Opacity > 0f || _localDamageFlash > 0f;
            if (_edgeSideShader == null && (visible || DamageFlash || CriticalHealthGlow || CriticalStatusGlow))
            {
                CreateEdgeShaders();
                WarmUpEdgeShaders(canvas);
            }
            if (!visible || area.Width < 1f || area.Height < 1f)
                return;
            float shorterSide = Math.Min(area.Width, area.Height);
            float glowOpacity = _healthGlow.Opacity * (lookMode ? GHHealthEffects.LookModeGlowFactor : 1f);
            DrawEdge(canvas, area, GHHealthEffects.GlowBand * _healthGlow.BandScale * shorterSide, _healthGlow.Color, glowOpacity);
            DrawTint(canvas, area, GHHealthEffects.GetFlashColor(_localDamageFlashTint), GHHealthEffects.GetFlashTintOpacity(_localDamageFlash));
        }

        /* An even tint of the whole area */
        private void DrawTint(SKCanvas canvas, SKRect area, uint color, float opacity)
        {
            byte alpha = GetAlpha(opacity);
            if (alpha == 0)
                return;
            _edgePaint.Color = new SKColor((byte)(color >> 16), (byte)(color >> 8), (byte)color, alpha);
            _edgePaint.ColorFilter = null;
            StartProfiling(GHProfilingStyle.Rect);
            canvas.DrawRect(area, _edgePaint);
            StopProfiling(GHProfilingStyle.Rect);
        }

        private static byte GetAlpha(float opacity)
        {
            return (byte)(255f * Math.Max(0f, Math.Min(1f, opacity)) + 0.5f);
        }

        /* A frame along the area's sides, strongest at the edge and clear at its inner side */
        private void DrawEdge(SKCanvas canvas, SKRect area, float band, uint color, float opacity)
        {
            byte alpha = GetAlpha(opacity);
            if (alpha == 0 || band < 1f)
                return;
            if (_edgeTint == null || _edgeTintColor != color)
            {
                _edgeTint?.Dispose();
                _edgeTint = SKColorFilter.CreateBlendMode(new SKColor((byte)(color >> 16), (byte)(color >> 8), (byte)color), SKBlendMode.SrcIn);
                _edgeTintColor = color;
            }
            _edgePaint.Color = SKColors.White.WithAlpha(alpha);
            _edgePaint.ColorFilter = _edgeTint;
            DrawFrame(canvas, area, band);
        }

        private void DrawFrame(SKCanvas canvas, SKRect area, float band)
        {
            _edgePaint.IsDither = true;

            /* The pieces are drawn in units of the band and meet at whole pixels, so that no seam shows */
            float seam = (float)Math.Floor(band) / band;
            StartProfiling(GHProfilingStyle.Rect);
            int i;
            for (i = 0; i < 4; i++)
            {
                bool right = (i & 1) != 0, bottom = (i & 2) != 0;
                canvas.Save();
                canvas.Translate(right ? area.Right : area.Left, bottom ? area.Bottom : area.Top);
                canvas.Scale(right ? -band : band, bottom ? -band : band);
                _edgePaint.Shader = _edgeCornerShader;
                canvas.DrawRect(0f, 0f, seam, seam, _edgePaint);
                if (!bottom)
                {
                    _edgePaint.Shader = _edgeSideShader;
                    canvas.DrawRect(0f, seam, seam, area.Height / band - 2f * seam, _edgePaint);
                }
                if (!right)
                {
                    _edgePaint.Shader = _edgeTopShader;
                    canvas.DrawRect(seam, 0f, area.Width / band - 2f * seam, seam, _edgePaint);
                }
                canvas.Restore();
            }
            _edgePaint.Shader = null;
            StopProfiling(GHProfilingStyle.Rect);
        }

        /* Draws both effects once at the lowest opacity, so that the graphics card's programs for them are ready before the first
           hit or glow */
        private void WarmUpEdgeShaders(SKCanvas canvas)
        {
            SKRect area = new SKRect(0f, 0f, 16f, 16f);
            DrawEdge(canvas, area, 4f, GHHealthEffects.CriticalHealthColor, 1f / 255f);
            DrawTint(canvas, area, GHHealthEffects.DamageColor, 1f / 255f);
        }

        private void CreateEdgeShaders()
        {
            SKPoint origin = new SKPoint(0f, 0f), inner = new SKPoint(1f, 1f);
            _edgeSideShader = CreateSquaredGradient(() => CreateFade(new SKPoint(1f, 0f), origin));
            _edgeTopShader = CreateSquaredGradient(() => CreateFade(new SKPoint(0f, 1f), origin));
            _edgeCornerShader = CreateSquaredGradient(() => SKShader.CreateRadialGradient(inner, 1f, _edgeFadeColors, null, SKShaderTileMode.Clamp));
        }

        private static readonly SKColor[] _edgeFadeColors = { SKColors.White.WithAlpha(0), SKColors.White };

        private static SKShader CreateFade(SKPoint clear, SKPoint opaque)
        {
            return SKShader.CreateLinearGradient(clear, opaque, _edgeFadeColors, null, SKShaderTileMode.Clamp);
        }

        private static SKShader CreateSquaredGradient(Func<SKShader> createGradient)
        {
            using (SKShader first = createGradient())
            using (SKShader second = createGradient())
                return SKShader.CreateCompose(first, second, SKBlendMode.Modulate);
        }

        private void DisposeHealthEffects()
        {
            _edgePaint.Dispose();
            _edgeTint?.Dispose();
            _edgeSideShader?.Dispose();
            _edgeTopShader?.Dispose();
            _edgeCornerShader?.Dispose();
        }
    }
}
