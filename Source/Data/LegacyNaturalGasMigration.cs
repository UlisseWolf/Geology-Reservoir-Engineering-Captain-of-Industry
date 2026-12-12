using System.Reflection;
using Mafi;
using Mafi.Collections;
using Mafi.Core.Products;
using Mafi.Core.Prototypes;

namespace GeologyReservoirEngineering.Data;

/// <summary>
/// Lets saves made with version 1.5.x and earlier, when this mod registered its own Natural Gas
/// product as <c>NaturalGasProduct</c>, load with the shared Community Products product
/// (<c>CommunityProducts.CP_NaturalGas</c>) instead.
///
/// A save stores every prototype reference (pipe and tank contents, recipe buffers, ship fuel,
/// the product slim-ID table, unlocked protos, and so on) as the prototype's string ID, and the
/// game resolves each one with <see cref="ProtosDb.TryGetProto{T}"/> while reading the save. An
/// ID that resolves to nothing becomes a "phantom" placeholder, which would silently empty every
/// pipe, tank, and buffer that held Natural Gas. The game offers a supported migration hook only
/// for recipes (<c>ProtoRegistrator.RegisterRecipeMigration</c>), not for products.
///
/// So, while a save loads, this class adds the old ID as an extra key in the database's private
/// ID lookup table (<c>ProtosDb.m_protoById</c>), pointing at the Community Products prototype.
/// The alias is added in <c>IMod.RegisterDependencies</c>, which the game calls after every
/// mod's prototypes are registered and the database is locked and initialized, and before it
/// reads the save's world state, and it is removed in <c>IMod.Initialize</c>, after the save has
/// been fully read. Nothing else changes: the per-type tables that drive every listing (UI,
/// research, slim-ID assignment) are separate and never see the alias, so the product appears
/// once. A save loaded this way is written back with the new ID the next time it is saved, so
/// the migration is permanent from that point on.
///
/// If a save somehow references both the old and the new ID (made with an older version of this
/// mod while Community Products 0.1.6 was also enabled), both resolve to the same product; the
/// game keeps the first slim-ID slot and logs a warning for the second, and the load continues.
///
/// This relies on a private field, so it may need updating after a game update; the field is
/// checked first (<see cref="GameMembers.TryGetField"/>), and if it is missing or changed the
/// migration logs a warning and does nothing, rather than failing the load.
///
/// Confidence: verified. A save written with the game's own <c>BlobWriter</c> and the old ID was
/// read back with <c>BlobReader</c> and resolved to the Community Products product (Mafi.Core
/// 0.8.8, offline test described in PR #17), and the in-game checklist of PR #17 was ticked by
/// the maintainer before merging.
/// </summary>
internal static class LegacyNaturalGasMigration {

    /// <summary>Private ID lookup table of <c>ProtosDb</c> (IL, Mafi.Core 0.8.8).</summary>
    private const string PROTO_BY_ID_FIELD = "m_protoById";

    private static Dict<Proto.ID, Proto>? s_aliasedTable;

    public static void BeginLoad(ProtosDb protosDb) {
        EndLoad();

        if (protosDb.TryGetProto(ModIds.Products.LegacyNaturalGas, out ProductProto _)) {
            // Something registers the old ID again; leave it alone.
            return;
        }

        if (!protosDb.TryGetProto(ModIds.Products.NaturalGas, out ProductProto naturalGas)) {
            Log.Warning($"[Geology & Reservoir Engineering] '{ModIds.Products.NaturalGas}' is not registered; " +
                $"saves referencing '{ModIds.Products.LegacyNaturalGas}' cannot be migrated.");
            return;
        }

        if (!GameMembers.TryGetField(typeof(ProtosDb), PROTO_BY_ID_FIELD, typeof(Dict<Proto.ID, Proto>),
                $"loading '{ModIds.Products.LegacyNaturalGas}' from 1.5.x saves as '{ModIds.Products.NaturalGas}'", out FieldInfo field)
            ) {
            return;
        }
        if (field.GetValue(protosDb) is not Dict<Proto.ID, Proto> table) {
            Log.Warning($"[Geology & Reservoir Engineering] ProtosDb.{PROTO_BY_ID_FIELD} is empty; " +
                $"saves referencing '{ModIds.Products.LegacyNaturalGas}' cannot be migrated.");
            return;
        }

        if (table.TryAdd(ModIds.Products.LegacyNaturalGas, naturalGas)) {
            s_aliasedTable = table;
            Log.Info($"[Geology & Reservoir Engineering] Loading '{ModIds.Products.LegacyNaturalGas}' " +
                $"from this save as '{ModIds.Products.NaturalGas}'.");
        }
    }

    public static void EndLoad() {
        s_aliasedTable?.Remove(ModIds.Products.LegacyNaturalGas);
        s_aliasedTable = null;
    }
}
