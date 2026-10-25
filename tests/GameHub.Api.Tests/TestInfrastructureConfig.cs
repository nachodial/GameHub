// [assembly: CollectionBehavior] — serializar las clases: comparten el servidor
// postgres y NpgsqlConnection.ClearAllPools() no debe correr durante otros tests.
[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]
