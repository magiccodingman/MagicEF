# Database-first status

MagicEF is model/protocol oriented, not code-first-only. Its input is an EF model that can be created deterministically; the protocol engine does not care how the entity sources originated.

The v1 core does not include the legacy reverse-scaffold repair commands for ambiguous indexes, constructors, `OnConfiguring`, or navigation-property separation. It also does not generate shared/frontend persistence mirrors. Those behaviors compensated for a particular database-first pipeline and would weaken the core architecture.

A future optional `MagicEF.DatabaseFirst` adapter may run after supported EF reverse scaffolding and before the normal MagicEF protocol. Such an adapter must keep cleanup concerns out of `magicef sync`, preserve developer-owned files, and feed the same normalized EF model descriptors into the core.

Today, a database-first project can use MagicEF if its reverse-scaffold process produces a buildable EF project and a deterministic `IDesignTimeDbContextFactory<TContext>`. Run the ordinary `init`, `sync`, and `validate` commands afterward. MagicEF will not protect entity files that the external reverse-scaffolder itself overwrites.

