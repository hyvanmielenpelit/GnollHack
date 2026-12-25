using System;
using System.Diagnostics;
using System.Threading;
#if GNH_MAUI
using GnollHackM;
#else
using Xamarin.Essentials;
#endif

namespace GnollHackX
{
    /* The sign drawn inside the status bar's battery */
    public enum GHBatterySign
    {
        None,   /* On battery power, or no battery */
        Plug,   /* External power is connected, but the battery is not charging: full, or held by a charge limit */
        Bolt    /* Charging */
    }

    /* Battery: the battery charge level and its consumption rate. The battery saving setting is in
       GHApp.cs */
    public static partial class GHApp
    {
        public static void InitializeBattery()
        {
            try
            {
                Battery.BatteryInfoChanged += Battery_BatteryInfoChanged;
                double chargeLevel = Battery.ChargeLevel;
                GHBatterySign batterySign = GetBatterySign(Battery.State, Battery.PowerSource);
                lock (_batteryLock)
                {
                    _batteryChargeLevel = chargeLevel;
                    _batteryChargeLevelTimeStamp = DateTime.Now;
                    _batterySign = batterySign;
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog(ex.Message);
            }
        }

        private static GHBatterySign GetBatterySign(BatteryState state, BatteryPowerSource powerSource)
        {
            if (state == BatteryState.NotPresent)
                return GHBatterySign.None;
            if (state == BatteryState.Charging)
                return GHBatterySign.Bolt;
#if WINDOWS
            // WORKAROUND(WA-MAUI-0042): PowerSource is Battery when a plugged-in battery is not charging on Windows
            if (state == BatteryState.NotCharging)
                return GHBatterySign.Plug;
#endif
            return powerSource == BatteryPowerSource.AC || powerSource == BatteryPowerSource.Usb
                || powerSource == BatteryPowerSource.Wireless ? GHBatterySign.Plug : GHBatterySign.None;
        }

        private static double _batteryChargeLevel = -1;
        private static GHBatterySign _batterySign = GHBatterySign.None;
        private static double _previousBatteryChargeLevel = -1;
        private static double _previousBatteryCheckPointChargeLevel = 2; /* Dummy initial value of 200% */
        private static DateTime _batteryChargeLevelTimeStamp;
        private static DateTime _previousBatteryChargeLevelTimeStamp;
        private static readonly object _batteryLock = new object();

        private static void Battery_BatteryInfoChanged(object sender, BatteryInfoChangedEventArgs e)
        {
            try
            {
                double chargediff;
                double prevcheckpointcharge;
                lock (_batteryLock)
                {
                    prevcheckpointcharge = _previousBatteryCheckPointChargeLevel;
                    _previousBatteryChargeLevel = _batteryChargeLevel;
                    _previousBatteryChargeLevelTimeStamp = _batteryChargeLevelTimeStamp;
                    _batteryChargeLevel = e.ChargeLevel;
                    _batterySign = GetBatterySign(e.State, e.PowerSource);
                    _batteryChargeLevelTimeStamp = DateTime.Now;
                    chargediff = _batteryChargeLevel - _previousBatteryChargeLevel;
                }

                if (chargediff < 0 && CurrentGHGame != null && e.ChargeLevel >= 0.04 && e.ChargeLevel <= 0.06 && e.ChargeLevel - prevcheckpointcharge < -0.0075)
                {
                    lock (_batteryLock)
                    {
                        _previousBatteryCheckPointChargeLevel = e.ChargeLevel;
                    }
                    CurrentGHGame?.SaveCheckPoint();
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog(ex.Message);
            }
        }

        public static double BatteryChargeLevel { get { lock (_batteryLock) { return _batteryChargeLevel * 100.0; } } }
        public static GHBatterySign BatterySign { get { lock (_batteryLock) { return _batterySign; } } }
        public static double BatteryConsumption
        {
            get
            {
                lock (_batteryLock)
                {
                    if (_batteryChargeLevel < 0 || _previousBatteryChargeLevel < 0)
                        return 0;
                    TimeSpan ts = _batteryChargeLevelTimeStamp - _previousBatteryChargeLevelTimeStamp;
                    double ms = ts.TotalMilliseconds;
                    if (ms > 0)
                    {
                        return (_previousBatteryChargeLevel - _batteryChargeLevel) * 100.0 * 1000.0 * 60.0 * 60.0 / ms;
                    }
                    else
                        return 0;
                }
            }
        }
    }
}
