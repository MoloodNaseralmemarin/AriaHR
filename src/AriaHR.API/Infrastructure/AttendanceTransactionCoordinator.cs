using System.Data;
using System.Data.Common;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using AriaHR.Modules.Identity.Infrastructure.Persistence;
using AriaHR.Shared.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace AriaHR.API.Infrastructure;

/// <summary>
/// Runs the device binding (IdentityDbContext) and the attendance write (AttendanceDbContext) in one
/// database transaction. Both contexts share the scoped <see cref="DbConnection"/> registered by the modules.
/// </summary>
public sealed class AttendanceTransactionCoordinator : IAttendanceTransactionCoordinator
{
    private readonly DbConnection _connection;
    private readonly IdentityDbContext _identityDbContext;
    private readonly AttendanceDbContext _attendanceDbContext;

    public AttendanceTransactionCoordinator(
        DbConnection connection,
        IdentityDbContext identityDbContext,
        AttendanceDbContext attendanceDbContext)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _identityDbContext = identityDbContext ?? throw new ArgumentNullException(nameof(identityDbContext));
        _attendanceDbContext = attendanceDbContext ?? throw new ArgumentNullException(nameof(attendanceDbContext));
    }

    public async Task<IAttendanceTransactionScope> BeginAsync(CancellationToken cancellationToken = default)
    {
        if (_connection.State != ConnectionState.Open)
        {
            await _connection.OpenAsync(cancellationToken);
        }

        IDbContextTransaction transaction = await _identityDbContext.Database.BeginTransactionAsync(cancellationToken);
        _identityDbContext.Database.UseTransaction(transaction.GetDbTransaction());
        _attendanceDbContext.Database.UseTransaction(transaction.GetDbTransaction());

        return new Scope(transaction, _identityDbContext, _attendanceDbContext);
    }

    private sealed class Scope : IAttendanceTransactionScope
    {
        private readonly IDbContextTransaction _transaction;
        private readonly IdentityDbContext _identityDbContext;
        private readonly AttendanceDbContext _attendanceDbContext;
        private bool _committed;

        public Scope(
            IDbContextTransaction transaction,
            IdentityDbContext identityDbContext,
            AttendanceDbContext attendanceDbContext)
        {
            _transaction = transaction;
            _identityDbContext = identityDbContext;
            _attendanceDbContext = attendanceDbContext;
        }

        public async Task CommitAsync(CancellationToken cancellationToken = default)
        {
            await _transaction.CommitAsync(cancellationToken);
            _committed = true;
            ClearTransaction();
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                if (!_committed)
                {
                    await _transaction.RollbackAsync();
                }
            }
            catch
            {
                // The connection may already be gone after a database failure.
            }
            finally
            {
                ClearTransaction();
                await _transaction.DisposeAsync();
            }
        }

        private void ClearTransaction()
        {
            _identityDbContext.Database.UseTransaction(null);
            _attendanceDbContext.Database.UseTransaction(null);
        }
    }
}
