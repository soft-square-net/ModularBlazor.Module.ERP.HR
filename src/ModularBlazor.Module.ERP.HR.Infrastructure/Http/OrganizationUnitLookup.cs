using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using soft.square.net.Organization.Contracts;
using soft.square.net.WebApi.Contracts.Tenancy;
using ModularBlazor.Module.ERP.HR.UseCases;

namespace ModularBlazor.Module.ERP.HR.Infrastructure.Http;

/// <summary>
/// <see cref="IUnitLookup"/> over Organization's local read API, through the gateway, as the caller: Organization decides
/// who may see a unit. Asked only when a company is given one. A unit outside the tenant counts as unknown.
/// </summary>
public sealed class OrganizationUnitLookup(HttpClient http, IHttpContextAccessor accessor, ITenantContext tenant,
    IOptions<HROptions> options) : IUnitLookup
{
    public const string Route = "/api/organization/";

    public async Task<UnitInfo?> FindAsync(Guid unitId, CancellationToken ct)
    {
        if (!Uri.TryCreate(options.Value.ApiBaseUrl, UriKind.Absolute, out var gateway) || gateway.Scheme is not ("http" or "https"))
            throw new UnitLookupUnavailableException("HR:ApiBaseUrl is not set to an http(s) address");

        http.BaseAddress = new Uri(gateway.ToString().TrimEnd('/') + Route);
        var incoming = accessor.HttpContext?.Request.Headers;
        if (incoming?.Authorization.ToString() is { Length: > 0 } authorization)
            http.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", authorization);
        var tenantId = incoming?[TenancyNames.Header].ToString() is { Length: > 0 } header ? header : tenant.TenantId;
        if (tenantId is not null) http.DefaultRequestHeaders.TryAddWithoutValidation(TenancyNames.Header, tenantId);

        try
        {
            var unit = await new HttpUnitDirectory(http).GetAsync(unitId, ct);
            return unit is { InTenant: true } ? new UnitInfo(unit.Id, unit.Path) : null;
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or NotSupportedException
                                      || (e is TaskCanceledException && !ct.IsCancellationRequested))
        {
            throw new UnitLookupUnavailableException($"Organization could not be reached: {e.Message}", e);
        }
    }
}
