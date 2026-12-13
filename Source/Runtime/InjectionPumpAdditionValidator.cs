using System.Collections.Generic;
using Mafi;
using Mafi.Core.Entities.Static.Layout;
using Mafi.Core.Entities.Validators;
using Mafi.Core.Prototypes;
using Mafi.Core.Terrain;
using Mafi.Core.Terrain.Generation;
using Mafi.Localization;

namespace GeologyReservoirEngineering.Runtime;

/// <summary>
/// Refuses to place an injection pump where no deposit it can recharge lies under it, the same
/// way the vanilla <c>WellPumpAdditionValidator</c> refuses a well pump with nothing to extract.
/// Without it, a pump could be built anywhere and then sit idle with "Invalid placement" (see
/// <see cref="InjectionPump.TryGetNewWork"/>).
///
/// The check uses the pump's center tile (<c>Transform.Position</c>, which becomes the entity's
/// <c>CenterTile</c>), the same tile <see cref="InjectionPump"/> and <c>GeologyRegenManager</c>
/// read deposits from (<c>Position2f.Tile2i</c>), so what the validator accepts is exactly what
/// the pump will recharge.
///
/// Registered explicitly in <see cref="GeologyReservoirEngineeringMod.RegisterDependencies"/>
/// under all its interfaces, like the vanilla validators that carry
/// <c>[GlobalDependency(RegistrationMode.AsAllInterfaces)]</c>; it does not carry that attribute
/// itself, so it cannot end up registered twice.
///
/// Confidence: verified (2.0.0 tested in game by the maintainer, game 0.8.8d, December 2026). The
/// interface, priority and result types are the ones the vanilla <c>WellPumpAdditionValidator</c>
/// uses (read from Mafi.Core 0.8.8 IL).
/// </summary>
public sealed class InjectionPumpAdditionValidator : IEntityAdditionValidator<LayoutEntityAddRequest> {

    private static readonly LocStr1 s_noCompatibleDeposit = Loc.Str1(
        "GeologyReservoirEngineering.InjectionPumpNeedsDeposit",
        "Must be built over a deposit it can recharge: {0}.",
        "Placement error for an injection pump; {0} is a comma-separated list of deposit types");

    private readonly IVirtualResourceManager m_virtualResourceManager;
    private readonly ProtosDb m_protosDb;

    public InjectionPumpAdditionValidator(IVirtualResourceManager virtualResourceManager, ProtosDb protosDb) {
        m_virtualResourceManager = virtualResourceManager;
        m_protosDb = protosDb;
    }

    /// <summary>Same priority as the vanilla well pump validator.</summary>
    public EntityValidatorPriority Priority => EntityValidatorPriority.Default;

    public EntityValidationResult CanAdd(LayoutEntityAddRequest addRequest) {
        if (addRequest.Proto is not InjectionPumpProto pump) {
            return EntityValidationResult.Success;
        }

        Tile2i tile = addRequest.Transform.Position.Tile2i;
        foreach (IVirtualTerrainResource resource in m_virtualResourceManager.RetrieveAllResourcesAt(tile)) {
            if (pump.AllowedResourceIds.Contains(id => id == resource.Product.Id)) {
                return EntityValidationResult.Success;
            }
        }

        // The validator runs while the player moves the pump around, so no debug text is built
        // here (vanilla passes none either).
        return EntityValidationResult.CreateError(s_noCompatibleDeposit.Format(allowedDepositNames(pump)), null!);
    }

    private string allowedDepositNames(InjectionPumpProto pump) {
        var names = new List<string>();
        foreach (Proto.ID id in pump.AllowedResourceIds) {
            if (m_protosDb.TryGetProto(id, out Proto deposit)) {
                names.Add(deposit.Strings.Name.TranslatedString);
            }
        }
        return string.Join(", ", names);
    }
}
