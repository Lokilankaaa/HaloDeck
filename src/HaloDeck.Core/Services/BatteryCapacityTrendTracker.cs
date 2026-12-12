namespace HaloDeck.Core.Services;

public readonly record struct BatteryTrendAssessment(
    bool IsDrainingOnAc,
    double EstimatedNetDischargeWatts,
    double DropMwh);

/// <summary>
/// Tracks fuel-gauge RemainingCapacity (mWh) and BatteryPercent over time while AC / USB-PD is connected.
/// Many handheld ECs (e.g., USB-PD power banks whose output is below system load) falsely report
/// Charging=true or bogus ChargeRate even while the battery pack is physically draining.
/// Physics (strictly decreasing mWh / %) overrides broken EC flags.
/// </summary>
public sealed class BatteryCapacityTrendTracker
{
    private readonly record struct Sample(DateTime Utc, double RemainingMwh, int Percent);

    private const double MinDropMwhToConfirmDrain = 30.0;
    private const double MinRiseMwhToClearDrain = 25.0;
    private static readonly TimeSpan MinSlopeWindow = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan MaxHistoryWindow = TimeSpan.FromSeconds(120);

    private readonly List<Sample> _samples = new();
    private bool _lastAcOnline;
    private bool _hasLastAc;
    private double _peakMwh;
    private DateTime _peakUtc;
    private int _peakPercent;
    private bool _drainingActive;
    private double _floorMwhWhileDraining;
    private int _floorPercentWhileDraining;
    private double _lastEstimatedWatts;

    public BatteryTrendAssessment Update(
        DateTime nowUtc,
        bool isAcOnline,
        double remainingMwh,
        int batteryPercent)
    {
        if (!_hasLastAc || _lastAcOnline != isAcOnline)
        {
            Reset(isAcOnline);
        }

        if (!isAcOnline)
        {
            return new BatteryTrendAssessment(false, 0.0, 0.0);
        }

        double mwh = remainingMwh > 0 ? remainingMwh : 0.0;
        int pct = Math.Clamp(batteryPercent, 0, 100);

        if (_samples.Count == 0)
        {
            _samples.Add(new Sample(nowUtc, mwh, pct));
            _peakMwh = mwh;
            _peakUtc = nowUtc;
            _peakPercent = pct;
            return new BatteryTrendAssessment(false, 0.0, 0.0);
        }

        // Only append when timestamp advances to avoid zero-dt division noise
        if (nowUtc > _samples[^1].Utc)
        {
            _samples.Add(new Sample(nowUtc, mwh, pct));
        }

        DateTime cutoff = nowUtc - MaxHistoryWindow;
        while (_samples.Count > 2 && _samples[0].Utc < cutoff)
        {
            _samples.RemoveAt(0);
        }

        if (_drainingActive)
        {
            bool mwhRecovered = mwh > 0 && _floorMwhWhileDraining > 0 && (mwh - _floorMwhWhileDraining) >= MinRiseMwhToClearDrain;
            bool pctRecovered = pct > _floorPercentWhileDraining;
            if (mwhRecovered || pctRecovered)
            {
                _drainingActive = false;
                _lastEstimatedWatts = 0.0;
                _peakMwh = mwh;
                _peakUtc = nowUtc;
                _peakPercent = pct;
                return new BatteryTrendAssessment(false, 0.0, 0.0);
            }

            if (mwh > 0 && (_floorMwhWhileDraining <= 0 || mwh < _floorMwhWhileDraining))
            {
                _floorMwhWhileDraining = mwh;
            }
            if (pct < _floorPercentWhileDraining)
            {
                _floorPercentWhileDraining = pct;
            }
        }
        else
        {
            if (mwh > _peakMwh)
            {
                _peakMwh = mwh;
                _peakUtc = nowUtc;
            }
            if (pct > _peakPercent)
            {
                _peakPercent = pct;
            }
        }

        double dropMwh = (_peakMwh > 0 && mwh > 0) ? Math.Max(0.0, _peakMwh - mwh) : 0.0;
        double elapsedFromPeakSec = (nowUtc - _peakUtc).TotalSeconds;
        bool droppedByMwh = dropMwh >= MinDropMwhToConfirmDrain && elapsedFromPeakSec >= MinSlopeWindow.TotalSeconds;
        bool droppedByPercent = _peakPercent > 0 && pct <= _peakPercent - 1;

        if (!_drainingActive && (droppedByMwh || droppedByPercent))
        {
            _drainingActive = true;
            _floorMwhWhileDraining = mwh;
            _floorPercentWhileDraining = pct;
        }

        if (!_drainingActive)
        {
            return new BatteryTrendAssessment(false, 0.0, dropMwh);
        }

        double estWatts = ComputeWindowSlopeWatts(nowUtc, mwh);
        if (estWatts <= 0.35 && dropMwh >= 20.0 && elapsedFromPeakSec >= MinSlopeWindow.TotalSeconds)
        {
            estWatts = Math.Clamp(Math.Round((dropMwh * 3.6) / elapsedFromPeakSec, 1), 0.5, 120.0);
        }
        if (estWatts > 0.35)
        {
            _lastEstimatedWatts = estWatts;
        }

        return new BatteryTrendAssessment(true, _lastEstimatedWatts, Math.Round(dropMwh, 1));
    }

    private double ComputeWindowSlopeWatts(DateTime nowUtc, double currentMwh)
    {
        if (currentMwh <= 0 || _samples.Count < 2)
        {
            return 0.0;
        }

        // Pick the earliest sample within the rolling window that still has >= MinSlopeWindow elapsed and valid mWh
        Sample? anchor = null;
        for (int i = 0; i < _samples.Count - 1; i++)
        {
            if (_samples[i].RemainingMwh > 0 && (nowUtc - _samples[i].Utc) >= MinSlopeWindow)
            {
                anchor = _samples[i];
                break;
            }
        }

        if (anchor is null)
        {
            return 0.0;
        }

        double drop = anchor.Value.RemainingMwh - currentMwh;
        double sec = (nowUtc - anchor.Value.Utc).TotalSeconds;
        if (drop < 15.0 || sec < MinSlopeWindow.TotalSeconds)
        {
            return 0.0;
        }

        return Math.Clamp(Math.Round((drop * 3.6) / sec, 1), 0.5, 120.0);
    }

    public void Reset(bool isAcOnline)
    {
        _samples.Clear();
        _lastAcOnline = isAcOnline;
        _hasLastAc = true;
        _peakMwh = 0;
        _peakUtc = DateTime.MinValue;
        _peakPercent = 0;
        _drainingActive = false;
        _floorMwhWhileDraining = 0;
        _floorPercentWhileDraining = 100;
        _lastEstimatedWatts = 0;
    }
}
