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
                bool isCharging = IsChargingState(Battery.State, Battery.PowerSource);
                lock (_batteryLock)
                {
                    _batteryChargeLevel = chargeLevel;
                    _batteryChargeLevelTimeStamp = DateTime.Now;
                    _isBatteryCharging = isCharging;
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog(ex.Message);
            }
        }

        /* Whether the charging sign is shown: the battery is charging, or full with external power connected.
           NotCharging, such as a charge limit holding the level, is not charging. */
        private static bool IsChargingState(BatteryState state, BatteryPowerSource powerSource)
        {
            return state == BatteryState.Charging
                || (state == BatteryState.Full && powerSource != BatteryPowerSource.Battery);
        }

        private static double _batteryChargeLevel = -1;
        private static bool _isBatteryCharging = false;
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
                    _isBatteryCharging = IsChargingState(e.State, e.PowerSource);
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
        public static bool IsBatteryCharging { get { lock (_batteryLock) { return _isBatteryCharging; } } }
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
