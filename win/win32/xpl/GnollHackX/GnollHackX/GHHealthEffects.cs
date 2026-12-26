using System;

#if GNH_MAUI
namespace GnollHackM
#else
namespace GnollHackX
#endif
{
    /* When the map flashes or its edges glow for the hero's health, in which color and how strongly. Free of UI types, so
       that the unit tests compile it. */
    public static class GHHealthEffects
    {
        /* Off, because drawing them takes a noticeable part of a frame on a weak graphics card */
        public const bool DefaultDamageFlash = false;
        public const bool DefaultCriticalHealthGlow = false;
        public const bool DefaultCriticalStatusGlow = false;

        /* A flash tints the whole map area evenly. A weak one has its strength times the weak tint
           opacity, and one of full strength has the full tint opacity. */
        public const float DamageFlashWeakTintOpacity = 0.16f;
        public const float DamageFlashFullTintOpacity = 0.22f;
        public const float CriticalHealthGlowOpacity = 0.45f;
        public const float CriticalHealthRotGlowOpacity = 0.60f; /* the darker color needs more */
        public const float StatusGlowOpacity = 0.60f;
        public const float LookModeGlowFactor = 0.5f;       /* of the glow's opacity, under Look Mode's border */
        public const float SmallestDamageStrength = 0.10f;  /* where the scale starts, for a share of almost 0 */
        public const double FullStrengthShare = 0.5;        /* of the maximum hit points, for a flash of full strength */
        public const double ThresholdShare = 0.1;           /* of the maximum hit points; less damage does not flash */
        public const int ThresholdHitPoints = 5;            /* nor does less than this */
        public const double FullUrgencyShare = 1.0 / 6.0;   /* the critical health glow gets stronger from this share down to 0 */

        /* The glow's width on every side, as a share of the shorter side of the map area */
        public const float GlowBand = 0.14f;                /* at mid-breath */

        /* The glow's phases, one for each danger, in the order they alternate */
        public const int CriticalHealthPhase = 0;
        public const int PhaseCount = 7;

        private static readonly bl_conditions[] _phaseConditions =
        {
            bl_conditions.NUM_BL_CONDITIONS, /* critical health is not a condition */
            bl_conditions.BL_COND_STONE, bl_conditions.BL_COND_STRNGL, bl_conditions.BL_COND_SUFFOC,
            bl_conditions.BL_COND_SLIME, bl_conditions.BL_COND_FOODPOIS, bl_conditions.BL_COND_TERMILL,
        };

        /* 0xRRGGBB */
        public const uint DamageColor = 0xC8463C;
        public const uint LevelLossColor = 0xA03CF0;
        public const uint CriticalHealthColor = 0xC8463C;
        public const uint CriticalHealthRotColor = 0x7D1E0F;
        public const uint PetrificationColor = 0xD2A064;
        public const uint StrangulationColor = 0x3246D2;
        public const uint SuffocationColor = 0x50D2F0;
        public const uint SlimeColor = 0x28A014;
        public const uint FoodPoisoningColor = 0xF5E650;
        public const uint TerminalIllnessColor = 0xDC3CC8;

        /* The least damage that flashes, as a share of the maximum hit points. All of them are always enough. */
        public static double GetDamageThreshold(int maximum)
        {
            return maximum > 0 ? Math.Min(1.0, Math.Max(ThresholdShare, (double)ThresholdHitPoints / maximum)) : ThresholdShare;
        }

        /* The flash's strength for damage as a share of the maximum hit points, in step with it */
        public static float GetDamageStrength(double share)
        {
            if (share <= 0.0)
                return 0f;
            return (float)(SmallestDamageStrength + (1.0 - SmallestDamageStrength) * Math.Min(1.0, share / FullStrengthShare));
        }

        /* For 1, 2 and 3 lost levels 0.7, 0.85 and 1, and less for a level loss that has partly faded */
        public static float GetLevelLossStrength(double levels)
        {
            return levels >= 1.0 ? (float)Math.Min(1.0, 0.55 + 0.15 * levels) : (float)(0.7 * Math.Max(0.0, levels));
        }

        /* How far the flash's color is from DamageColor to LevelLossColor: most of the way for the first level, and half of
           the rest for each further one */
        public static float GetLevelLossTint(double levels)
        {
            return levels > 0.0 ? (float)(1.0 - 0.2 * Math.Pow(0.5, Math.Max(1.0, levels) - 1.0)) : 0f;
        }

        /* Two reasons for a flash make it stronger than either alone, and at most 1 */
        public static float CombineStrengths(float a, float b)
        {
            return Math.Min(1f, a + b - a * b);
        }

        /* In step with the strength for weak flashes, and rising faster for strong ones */
        public static float GetFlashTintOpacity(float strength)
        {
            return strength * (DamageFlashWeakTintOpacity + (DamageFlashFullTintOpacity - DamageFlashWeakTintOpacity) * strength * strength);
        }

        public static uint GetFlashColor(float tint)
        {
            return MixColors(DamageColor, LevelLossColor, tint);
        }

        public static uint MixColors(uint from, uint to, float share)
        {
            return (MixChannel(from, to, 16, share) << 16) | (MixChannel(from, to, 8, share) << 8) | MixChannel(from, to, 0, share);
        }

        private static uint MixChannel(uint from, uint to, int shift, float share)
        {
            float a = (from >> shift) & 0xFF;
            float b = (to >> shift) & 0xFF;
            return (uint)(a + (b - a) * share + 0.5f);
        }

        /* 0.5 to 1, stronger as the hit points run out. Whether the glow shows is the engine's critical hit points mark's
           decision, not this method's. */
        public static float GetCriticalHealthLevel(int hitPoints, int maximum)
        {
            if (maximum <= 0)
                return 0.5f;
            double left = Math.Max(0, hitPoints) / (maximum * FullUrgencyShare);
            return (float)(1.0 - 0.5 * Math.Min(1.0, left));
        }

        /* One bit for each phase whose danger is present */
        public static int GetPhases(float criticalHealthLevel, ulong conditionBits, bool criticalStatusGlow)
        {
            int phases = criticalHealthLevel > 0f ? 1 << CriticalHealthPhase : 0;
            int i;
            for (i = CriticalHealthPhase + 1; criticalStatusGlow && i < PhaseCount; i++)
            {
                if (Has(conditionBits, _phaseConditions[i]))
                    phases |= 1 << i;
            }
            return phases;
        }

        public static uint GetPhaseColor(int phase, ulong conditionBits)
        {
            switch (phase)
            {
            case CriticalHealthPhase:
                return Has(conditionBits, bl_conditions.BL_COND_ROT) ? CriticalHealthRotColor : CriticalHealthColor;
            case 1:
                return PetrificationColor;
            case 2:
                return StrangulationColor;
            case 3:
                return SuffocationColor;
            case 4:
                return SlimeColor;
            case 5:
                return FoodPoisoningColor;
            default:
                return TerminalIllnessColor;
            }
        }

        public static float GetPhaseOpacity(int phase, float criticalHealthLevel, ulong conditionBits)
        {
            if (phase != CriticalHealthPhase)
                return StatusGlowOpacity;
            return criticalHealthLevel * (Has(conditionBits, bl_conditions.BL_COND_ROT) ? CriticalHealthRotGlowOpacity : CriticalHealthGlowOpacity);
        }

        private static bool Has(ulong bits, bl_conditions condition)
        {
            return (bits & (1UL << (int)condition)) != 0;
        }
    }

    /* The damage flash over time, in seconds of any steady clock. Damage below the threshold does not flash. It waits, and
       flashes together with later damage once they reach the threshold. Damage and lost levels that flash add up for as long
       as they are visible: a hit during a flash keeps it lit and makes it stronger, and what has faded no longer counts. The strength
       rises at most every MinimumIntervalSeconds, so that there are at most two flashes a second. A lost level tints a
       running flash at once, whatever its strength, and the tint stays until the flash ends, so that its color changes only
       once. */
    public sealed class GHDamageFlash
    {
        public const double RiseSeconds = 0.08;             /* from 0 to full strength */
        public const double HoldSeconds = 0.25;
        public const double LevelLossHoldSeconds = 0.45;
        public const double TintSeconds = 0.15;             /* from no tint to a full one */
        public const double FadeSeconds = 0.80;             /* from any strength to 0, so that weak flashes last as long */
        public const double MinimumIntervalSeconds = 0.55;
        public const double MaximumGapSeconds = 1.0;        /* longer without a frame, and the flash is over */
        public const double WaitSeconds = 3.0;              /* longer without further damage, and the waiting damage no longer counts */

        private float _level = 0f;
        private float _fadeFrom = 0f;                       /* the level that the fade started at */
        private float _target = 0f;                         /* above _level while a rise is due or running */
        private bool _rising = false;
        private double _riseStart = double.NegativeInfinity;
        private double _holdUntil = double.NegativeInfinity;
        private double _last = double.NegativeInfinity;
        private float _tintTarget = 0f;
        private double _damage = 0.0;                       /* the damage still visible, as a share of the maximum hit points */
        private double _levels = 0.0;                       /* the lost levels still visible */
        private double _waiting = 0.0;                      /* the damage below the threshold, as a share like _damage */
        private double _waitUntil = double.NegativeInfinity;

        /* The share of the level loss color, 0 to 1 */
        public float Tint { get; private set; }

        /* Damage and the least damage that flashes, as shares of the maximum hit points */
        public void AddDamage(double share, double threshold, double now)
        {
            if (share <= 0.0)
                return;
            ClearAfterGap(now);
            if (now > _waitUntil)
                _waiting = 0.0;
            _waiting += share;
            _waitUntil = now + WaitSeconds;
            if (_damage + _waiting < threshold - 1e-9)
                return;
            share = _waiting;
            _waiting = 0.0;
            Add(share, 0, now);
        }

        public void AddLevelLoss(int levels, double now)
        {
            if (levels <= 0)
                return;
            ClearAfterGap(now);
            Add(0.0, levels, now);
        }

        private void ClearAfterGap(double now)
        {
            if (now - _last > MaximumGapSeconds)
            {
                Clear();
                _last = now;
            }
        }

        private void Add(double share, int levels, double now)
        {
            _damage += share;
            _levels += levels;
            _target = Math.Max(_target, GHHealthEffects.CombineStrengths(GHHealthEffects.GetDamageStrength(_damage), GHHealthEffects.GetLevelLossStrength(_levels)));
            _holdUntil = Math.Max(_holdUntil, now + (levels > 0 ? LevelLossHoldSeconds : HoldSeconds));
            if (levels > 0)
                _tintTarget = Math.Max(_tintTarget, GHHealthEffects.GetLevelLossTint(_levels));
        }

        /* The strength for a frame, 0 to 1 */
        public float Update(double now)
        {
            double elapsed = Math.Max(0.0, now - _last);
            if (elapsed > MaximumGapSeconds)
            {
                Clear();
                elapsed = 0.0;
            }
            _last = Math.Max(_last, now);
            float levelBefore = _level;

            if (_target > _level && !_rising && now - _riseStart >= MinimumIntervalSeconds)
            {
                _rising = true;
                _riseStart = now;
            }
            if (_rising)
            {
                _level = Math.Min(_target, _level + (float)(elapsed / RiseSeconds));
                if (_level >= _target)
                {
                    _rising = false;
                    _target = 0f;
                    _fadeFrom = _level;
                    _holdUntil = Math.Max(_holdUntil, now + (_tintTarget > 0f ? LevelLossHoldSeconds : HoldSeconds));
                }
            }
            else if (_target > _level)
            {
                /* A stronger flash is due but too early: stay lit until then */
            }
            else
            {
                _target = 0f;
                if (now > _holdUntil)
                {
                    float faded = Math.Max(0f, _level - _fadeFrom * (float)(elapsed / FadeSeconds));
                    double kept = _level > 0f ? faded / _level : 0.0;
                    _damage *= kept;
                    _levels *= kept;
                    _level = faded;
                }
                else
                    _fadeFrom = _level;
                if (_level <= 0f)
                    _tintTarget = 0f;
            }
            if (levelBefore <= 0f)
                Tint = _tintTarget;
            else
                Tint = Math.Min(_tintTarget, Tint + (float)(elapsed / TintSeconds));
            return _level;
        }

        public void Clear()
        {
            _level = 0f;
            _fadeFrom = 0f;
            _target = 0f;
            _rising = false;
            _riseStart = double.NegativeInfinity;
            _holdUntil = double.NegativeInfinity;
            _last = double.NegativeInfinity;
            _tintTarget = 0f;
            Tint = 0f;
            _damage = 0.0;
            _levels = 0.0;
            _waiting = 0.0;
            _waitUntil = double.NegativeInfinity;
        }
    }

    /* The glow over time, in seconds of any steady clock. It breathes: its opacity swells and ebbs, and its band follows a
       little later. One danger breathes on its own, critical health faster and deeper as the hit points run out. Several take turns, each
       for one breath, and a new one is shown at once. Every change of color is a cross-fade of FadeSeconds. */
    public sealed class GHGlowCycle
    {
        public const double PhaseSeconds = 2.5;             /* including the fade into the phase */
        public const double FadeSeconds = 0.5;
        public const double CalmBreathSeconds = 3.6;        /* deadly conditions, and barely critical health */
        public const double UrgentBreathSeconds = 2.0;      /* critical health with hardly any hit points left */
        public const double InhaleShare = 0.4;              /* of a breath; the rest is the slower ebb */
        public const double BandDelayShare = 0.08;          /* of a breath */
        public const float CalmDepth = 0.16f;               /* of the opacity and the band, up and down */
        public const float UrgentDepth = 0.26f;
        public const double MaximumBreathSpeed = 6.0;       /* of the swell from -1 to 1, a second; smooths a restarted breath */

        private int _phases = 0;
        private int _phase = 0;
        private double _phaseStart = 0.0;
        private double _last = double.NegativeInfinity;
        private double _breath = 0.0;       /* position in the breath, 0 to 1, from its lowest point */
        private float _swell = -1f;         /* of the opacity, -1 to 1 */
        private float _bandSwell = -1f;     /* of the band, -1 to 1 */
        private float _baseOpacity = 0f;    /* without the breath */
        private double _fadeStart = double.NegativeInfinity;
        private uint _fromColor = 0, _toColor = 0;
        private float _fromOpacity = 0f, _toOpacity = 0f;

        public uint Color { get; private set; }
        public float Opacity { get; private set; }
        /* What to multiply the band by */
        public float BandScale { get; private set; }

        public void Update(int phases, float criticalHealthLevel, ulong conditionBits, double now)
        {
            int added = phases & ~_phases;
            bool alone = (phases & (phases - 1)) == 0;
            if (added != 0)
                SetPhase(GetNextPhase(added, GHHealthEffects.PhaseCount - 1), now);
            else if (phases != 0 && ((phases & (1 << _phase)) == 0 || (!alone && now - _phaseStart >= PhaseSeconds)))
                SetPhase(GetNextPhase(phases, _phase), now);
            _phases = phases;

            uint color = phases != 0 ? GHHealthEffects.GetPhaseColor(_phase, conditionBits) : _toColor;
            float opacity = phases != 0 ? GHHealthEffects.GetPhaseOpacity(_phase, criticalHealthLevel, conditionBits) : 0f;
            if (color != _toColor || opacity != _toOpacity)
            {
                _fromColor = _baseOpacity > 0f ? Color : color;
                _fromOpacity = _baseOpacity;
                _toColor = color;
                _toOpacity = opacity;
                _fadeStart = now;
            }

            float t = (float)Math.Max(0.0, Math.Min(1.0, (now - _fadeStart) / FadeSeconds));
            t = t * t * (3f - 2f * t);
            _baseOpacity = _fromOpacity + (_toOpacity - _fromOpacity) * t;
            Color = GHHealthEffects.MixColors(_fromColor, _toColor, t);

            /* From 0 to 1 as critical hit points run out */
            float urgency = phases == 1 << GHHealthEffects.CriticalHealthPhase ? Math.Max(0f, Math.Min(1f, 2f * criticalHealthLevel - 1f)) : 0f;
            double breathSeconds = alone ? CalmBreathSeconds + (UrgentBreathSeconds - CalmBreathSeconds) * urgency : PhaseSeconds;
            double elapsed = Math.Max(0.0, Math.Min(0.1, now - _last));
            _last = now;
            _breath += elapsed / breathSeconds;
            _breath -= Math.Floor(_breath);
            float step = (float)(MaximumBreathSpeed * elapsed);
            _swell = Approach(_swell, GetSwell(_breath), step);
            _bandSwell = Approach(_bandSwell, GetSwell(_breath - BandDelayShare), step);
            float depth = CalmDepth + (UrgentDepth - CalmDepth) * urgency;
            Opacity = _baseOpacity * (1f + depth * _swell);
            BandScale = 1f + depth * _bandSwell;
        }

        /* -1 at the start of a breath, 1 after the inhale, and smooth throughout */
        public static float GetSwell(double breath)
        {
            breath -= Math.Floor(breath);
            double angle = breath < InhaleShare ? breath / InhaleShare : 1.0 + (breath - InhaleShare) / (1.0 - InhaleShare);
            return (float)-Math.Cos(Math.PI * angle);
        }

        private static float Approach(float value, float target, float step)
        {
            return value < target ? Math.Min(target, value + step) : Math.Max(target, value - step);
        }

        private void SetPhase(int phase, double now)
        {
            _phase = phase;
            _phaseStart = now;
            _breath = 0.0;
        }

        /* The first phase of the set after the given one, wrapping around */
        private static int GetNextPhase(int phases, int after)
        {
            int i;
            for (i = 1; i <= GHHealthEffects.PhaseCount; i++)
            {
                int phase = (after + i) % GHHealthEffects.PhaseCount;
                if ((phases & (1 << phase)) != 0)
                    return phase;
            }
            return after;
        }
    }
}
