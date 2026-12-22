namespace ModularBlazor.Module.ERP.HR.UseCases;

public sealed record CompanyInfo(string Code, string NameEn, string NameAr, string BaseCurrency, bool IsActive, int Version);

public interface ICompanyLookup
{
    /// <summary>Null: MasterData has no such company, or the caller may not see it.</summary>
    /// <exception cref="MasterDataUnavailableException">MasterData could not be asked.</exception>
    Task<CompanyInfo?> FindAsync(string code, CancellationToken ct);
}

public sealed class MasterDataUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

public sealed record UnitInfo(Guid Id, string Path);

public interface IUnitLookup
{
    /// <summary>The unit, as the caller may see it; null when there is none (or it is outside the tenant).</summary>
    /// <exception cref="UnitLookupUnavailableException">Organization could not be asked.</exception>
    Task<UnitInfo?> FindAsync(Guid unitId, CancellationToken ct);
}

public sealed class UnitLookupUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

internal static class Stale
{
    public static string Message(string what) => $"{what} was changed by someone else; reload it and try again.";
}
