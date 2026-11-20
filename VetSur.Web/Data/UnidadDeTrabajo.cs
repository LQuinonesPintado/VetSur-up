using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;
using System.Data.Common;

namespace VetSur.Web.Data;

public interface IRepositorio<T> where T : class
{
    IQueryable<T> Consulta { get; }
    ValueTask<T?> BuscarAsync(int id);
    void Agregar(T entity);
}

public interface IUnidadDeTrabajo
{
    IRepositorio<T> Repositorio<T>() where T : class;
    Task GuardarAsync();
    Task<TResult> EscribirAsync<TResult>(Func<Task<TResult>> operacion);
}

public sealed class UnidadDeTrabajo(VetSurDb db) : IUnidadDeTrabajo
{
    public IRepositorio<T> Repositorio<T>() where T : class => new RepositorioEf<T>(db.Set<T>());
    public async Task GuardarAsync() => await db.SaveChangesAsync();

    public async Task<TResult> EscribirAsync<TResult>(Func<Task<TResult>> operacion)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await using DbCommand command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = transaction.GetDbTransaction();
        command.CommandText = """
            DECLARE @resultado int;
            EXEC @resultado = sp_getapplock @Resource=N'VetSur:escrituras', @LockMode='Exclusive',
                 @LockOwner='Transaction', @LockTimeout=10000;
            IF @resultado < 0 THROW 50001, 'VetSur: no se pudo obtener el bloqueo.', 1;
            """;
        await command.ExecuteNonQueryAsync();
        var resultado = await operacion();
        await transaction.CommitAsync();
        return resultado;
    }

    private sealed class RepositorioEf<T>(DbSet<T> conjunto) : IRepositorio<T> where T : class
    {
        public IQueryable<T> Consulta => conjunto;
        public ValueTask<T?> BuscarAsync(int id) => conjunto.FindAsync(id);
        public void Agregar(T entity) => conjunto.Add(entity);
    }
}
