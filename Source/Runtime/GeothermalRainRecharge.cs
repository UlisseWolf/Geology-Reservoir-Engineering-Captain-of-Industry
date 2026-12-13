using System;
using Mafi;
using Mafi.Core.Environment;
using Mafi.Core.Prototypes;
using Mafi.Core.Products;
using Mafi.Core.Simulation;
using Mafi.Core.Terrain;
using Mafi.Core.Terrain.Generation;
using GeologyReservoirEngineering.Logic;

namespace GeologyReservoirEngineering.Runtime;

/// <summary>
/// Rain refills the three geothermal deposit types, each by a share of what the game gives
/// groundwater: 10 % for low enthalpy, 5 % for medium, 1 % for high (<see cref="RainRecharge"/>).
///
/// The game refills groundwater on every new day, by configured capacity × 0.185 % × the day's
/// rain intensity, up to the deposit's capacity (<c>GroundWaterManager.onNewDay</c>, IL of
/// Mafi.Core 0.8.8). This service does the same for the geothermal deposits, on the same
/// calendar event (<see cref="ICalendar.NewDay"/>), with the same rain
/// (<see cref="IWeatherManager.RainIntensity"/>), and adds the whole units with
/// <see cref="IVirtualTerrainResource.AddAsMuchAs"/>, which stops at capacity like the game's.
/// The fraction of a unit left each day is carried to the next by a <see cref="RainLedger{TKey}"/>.
///
/// Every deposit of a type is listed with <see cref="VirtualResourceManager.GetAllResourcesFor"/>,
/// the call the game itself uses for groundwater; it is on the game's class, not on its
/// interface, so this service turns itself off with a log line if another implementation is
/// registered (none in 0.8.8). Nothing here is saved: the subscription is non-saveable, and a
/// reload loses at most one unit per deposit.
///
/// Confidence: verified (2.0.0 tested in game by the maintainer, game 0.8.8d, December 2026). The
/// game's refill was read from the IL; the public members used here come from the game's metadata.
/// </summary>
internal sealed class GeothermalRainRecharge : IDisposable {

    private readonly ICalendar m_calendar;
    private readonly IWeatherManager m_weatherManager;
    private readonly VirtualResourceManager m_resourceManager;
    private readonly (VirtualResourceProductProto Proto, GeothermalTier Tier)[] m_deposits;
    private readonly RainLedger<IVirtualTerrainResource> m_ledger = new();

    private GeothermalRainRecharge(ICalendar calendar, IWeatherManager weatherManager, VirtualResourceManager resourceManager,
        (VirtualResourceProductProto, GeothermalTier)[] deposits) {
        m_calendar = calendar;
        m_weatherManager = weatherManager;
        m_resourceManager = resourceManager;
        m_deposits = deposits;
        ((IEventNonSaveable)m_calendar.NewDay).AddNonSaveable(this, onNewDay);
    }

    /// <summary>Starts the service, or returns null with a log line if the game does not offer what it needs.</summary>
    public static GeothermalRainRecharge? TryStart(ICalendar calendar, IWeatherManager weatherManager,
        IVirtualResourceManager resourceManager, ProtosDb protosDb) {
        if (resourceManager is not VirtualResourceManager manager) {
            Log.Warning("[Geology & Reservoir Engineering] The virtual resource manager is not the game's own. Skipping: rain refill of geothermal deposits.");
            return null;
        }
        var deposits = new (VirtualResourceProductProto, GeothermalTier)[] {
            (find(protosDb, ModIds.VirtualResources.GeothermalHighEnthalpy), GeothermalTier.High),
            (find(protosDb, ModIds.VirtualResources.GeothermalMediumEnthalpy), GeothermalTier.Medium),
            (find(protosDb, ModIds.VirtualResources.GeothermalLowEnthalpy), GeothermalTier.Low),
        };
        foreach ((VirtualResourceProductProto proto, GeothermalTier _) in deposits) {
            if (proto == null) {
                Log.Warning("[Geology & Reservoir Engineering] A geothermal deposit type is missing. Skipping: rain refill of geothermal deposits.");
                return null;
            }
        }
        return new GeothermalRainRecharge(calendar, weatherManager, manager, deposits);
    }

    private static VirtualResourceProductProto find(ProtosDb protosDb, Proto.ID id) {
        protosDb.TryGetProto(id, out VirtualResourceProductProto proto);
        return proto;
    }

    /// <summary>The tier of a geothermal deposit type, or null for any other deposit.</summary>
    public static GeothermalTier? TierOf(Proto.ID depositId) {
        if (depositId == ModIds.VirtualResources.GeothermalHighEnthalpy) {
            return GeothermalTier.High;
        }
        if (depositId == ModIds.VirtualResources.GeothermalMediumEnthalpy) {
            return GeothermalTier.Medium;
        }
        if (depositId == ModIds.VirtualResources.GeothermalLowEnthalpy) {
            return GeothermalTier.Low;
        }
        return null;
    }

    public void Dispose() {
        ((IEventNonSaveable)m_calendar.NewDay).RemoveNonSaveable(this, onNewDay);
    }

    private void onNewDay() {
        Percent rain = m_weatherManager.RainIntensity;
        if (rain.IsNotPositive) {
            return;
        }
        foreach ((VirtualResourceProductProto proto, GeothermalTier tier) in m_deposits) {
            foreach (IVirtualTerrainResource deposit in m_resourceManager.GetAllResourcesFor(proto)) {
                int units = m_ledger.Credit(deposit, RainRecharge.DailyNumerator(deposit.ConfiguredCapacity.Value, rain.RawValue, tier));
                if (units > 0) {
                    deposit.AddAsMuchAs(new Quantity(units));
                }
            }
        }
    }
}
