using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.EnglishAndMaths;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.ShortCourse;
using System.Data;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.TestHelpers;

public class SqlDatabase : IDisposable
{
    private bool _isDisposed;
    private const string _source = "(localdb)\\MSSQLLocalDB";
    private const string _authentication = "Integrated Security=True";

    public DatabaseInfo DatabaseInfo { get; } = new DatabaseInfo();
    public ApprenticeshipEarningsDataContext DbContext { get; private set; }

    public SqlDatabase(string? dbName = null)
    {
        DatabaseInfo.SetDatabaseName(dbName ?? Guid.NewGuid().ToString());
        CreateTestDatabase();

        var options = new DbContextOptionsBuilder<ApprenticeshipEarningsDataContext>()
            .UseSqlServer(new SqlConnection(DatabaseInfo.ConnectionString), optionsBuilder => optionsBuilder.CommandTimeout(7200)) //7200=2hours
            .Options;
        DbContext = new ApprenticeshipEarningsDataContext(options);
    }

    public async Task<ApprenticeshipLearningEntity?> GetApprenticeshipLearning(Guid learningKey)
    {
        ClearCachedEntities();

        var learningEntity = await DbContext.ApprenticeshipLearnings
            .Include(x => x.Episodes)
                .ThenInclude(y => y.EarningsProfile)
                .ThenInclude(y => y.Instalments)
            .Include(x => x.Episodes)
                .ThenInclude(y => y.EarningsProfile)
                .ThenInclude(y => y.ApprenticeshipAdditionalPayments)
            .Include(x => x.Episodes)
            .Include(x => x.Episodes)
                .ThenInclude(y => y.Prices)
            .Include(x => x.Episodes)
            .Include(x => x.Episodes)
                .ThenInclude(y => y.EarningsProfile)
                .ThenInclude(y => y.EnglishAndMathsCourses)
            .Include(x => x.Episodes)
                .ThenInclude(y => y.EarningsProfile)
                .ThenInclude(y => y.EnglishAndMathsCourses)
                .ThenInclude(y => y.Instalments)
            .Include(x => x.Episodes)
                .ThenInclude(y => y.EarningsProfile)
                .ThenInclude(y => y.EnglishAndMathsCourses)
                .ThenInclude(y => y.AdditionalPayments)
            .SingleOrDefaultAsync(x => x.LearningKey == learningKey);

        return learningEntity;
    }

    public async Task<ShortCourseLearningEntity?> GetShortCourseLearning(Guid learningKey)
    {
        ClearCachedEntities();

        var learningEntity = await DbContext.ShortCourseLearnings
            .Include(x => x.Episodes)
                .ThenInclude(y => y.EarningsProfile)
                .ThenInclude(y => y.Instalments)
            .SingleOrDefaultAsync(x => x.LearningKey == learningKey);

        return learningEntity;
    }


    public async Task<List<ApprenticeshipEarningsProfileHistoryEntity>> GetHistory(Guid earningsProfileId)
    {
        return await DbContext.EarningsProfileHistories2
            .Where(x => x.EarningsProfileId == earningsProfileId)
            .OrderByDescending(x => x.CreatedOn)
            .ToListAsync();
    }

    public async Task<List<EnglishAndMathsEarningsProfileHistoryEntity>> GetEnglishAndMathsHistory(Guid englishAndMathsKey)
    {
        return await DbContext.EnglishAndMathsEarningsProfileHistories
            .Where(x => x.EnglishAndMathsKey == englishAndMathsKey)
            .OrderByDescending(x => x.CreatedOn)
            .ToListAsync();
    }

    public async Task<List<ShortCourseEarningsProfileHistoryEntity>> GetShortCourseHistory(Guid earningsProfileId)
    {
        return await DbContext.ShortCourseEarningsProfileHistories
            .Where(x => x.EarningsProfileId == earningsProfileId)
            .OrderByDescending(x => x.CreatedOn)
            .ToListAsync();
    }

    public async Task<List<PaymentsReconciliationMessageEntity>> GetPaymentsReconciliationMessages(Guid earningsId)
    {
        return await DbContext.PaymentsReconciliationMessages
            .Include(x => x.Periods)
            .Where(x => x.EarningsId == earningsId)
            .ToListAsync();
    }

    private void CreateTestDatabase()
    {
        Directory.CreateDirectory("C:\\temp");
        var dbConnectionString = @$"Data Source={_source};Initial Catalog={DatabaseInfo.DatabaseName};{_authentication};MultipleActiveResultSets=True;Pooling=False;Connect Timeout=90;;Trusted_Connection=True;TrustServerCertificate=True";
        var masterConnectionString = @$"Data Source={_source};Initial Catalog=master;{_authentication};MultipleActiveResultSets=true;Trusted_Connection=True;TrustServerCertificate=True";

        DatabaseInfo.SetConnectionString(dbConnectionString);

        using var dbConn = new SqlConnection(masterConnectionString);
        try
        {
            var sql = @$"CREATE DATABASE [{DatabaseInfo.DatabaseName}] ON PRIMARY
                     (NAME = [{DatabaseInfo.DatabaseName}_Data],
                      FILENAME = 'C:\\temp\\{DatabaseInfo.DatabaseName}.mdf')
                      LOG ON (NAME = [{DatabaseInfo.DatabaseName}_Log],
                      FILENAME = 'C:\\temp\\{DatabaseInfo.DatabaseName}.ldf')";



            using var cmd = new SqlCommand(sql, dbConn);
            dbConn.Open();
            cmd.ExecuteNonQuery();

        }
        catch (Exception ex)
        {
            Console.WriteLine($"[{nameof(SqlDatabaseModel)}] {nameof(CreateTestDatabase)} failed. Exception={ex}");
        }
        finally
        {
            if (dbConn.State == ConnectionState.Open)
            {
                dbConn.Close();
            }
        }
    }

    private void DeleteTestDatabase()
    {
        try
        {
            var files = new List<string>();
            using var dbConn = new SqlConnection(DatabaseInfo.ConnectionString);
            using var cmd = new SqlCommand("SELECT DB_NAME()", dbConn);
            dbConn.Open();
            var dbName = cmd.ExecuteScalar();
            cmd.CommandText = "SELECT filename FROM sysfiles";
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    files.Add((string)reader["filename"]);
                }
            }
            cmd.CommandText = $"ALTER DATABASE [{dbName}] SET OFFLINE WITH ROLLBACK IMMEDIATE";
            cmd.ExecuteNonQuery();
            cmd.CommandText = $"EXEC sp_detach_db '{dbName}', 'true';";
            cmd.ExecuteNonQuery();
            dbConn.Close();

            files.ForEach(DeleteFile);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[{nameof(SqlDatabase)}] {nameof(DeleteTestDatabase)} exception thrown: {ex.Message}");
            throw ex;
        }
    }

    private static void DeleteFile(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[{nameof(SqlDatabase)}] {nameof(DeleteFile)} exception thrown: {ex.Message}");
        }
    }

    /// <summary>
    /// Prevents tests asserting against cached entities that will have been modified outside of the DbContext
    /// </summary>
    private void ClearCachedEntities()
    {
        foreach (var entry in DbContext.ChangeTracker.Entries().ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_isDisposed) return;

        if (disposing)
        {
            DeleteTestDatabase();
        }

        _isDisposed = true;
    }
}