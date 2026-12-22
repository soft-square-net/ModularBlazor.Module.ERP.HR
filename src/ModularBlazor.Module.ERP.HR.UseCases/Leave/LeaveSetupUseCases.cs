using ModularBlazor.Module.ERP.HR.Core.LeaveAggregate;
using ModularBlazor.Module.ERP.HR.UseCases.Companies;

namespace ModularBlazor.Module.ERP.HR.UseCases.Leave;

public sealed record LeaveTierDto(int FromYearsOfService, decimal DaysPerYear);

public sealed record LeaveTypeDto(
    string CompanyCode, string Code, string NameEn, string NameAr, bool IsPaid, bool HasBalance, decimal MaxCarryOver,
    IReadOnlyList<LeaveTierDto> Tiers, bool IsActive, int Version)
{
    public static LeaveTypeDto From(LeaveType t) => new(t.CompanyCode, t.Code, t.NameEn, t.NameAr, t.IsPaid, t.HasBalance, t.MaxCarryOver,
        [.. t.Tiers.Select(x => new LeaveTierDto(x.FromYearsOfService, x.DaysPerYear))], t.IsActive, t.Version);
}

public sealed record LeaveTypeInput(
    string? NameEn, string? NameAr, bool IsPaid, bool HasBalance, decimal MaxCarryOver, IReadOnlyList<LeaveTierDto>? Tiers)
{
    internal LeaveTypeDetails ToDetails() => new(NameEn, NameAr, IsPaid, HasBalance, MaxCarryOver, Tiers?.Select(t => new LeaveTier(t.FromYearsOfService, t.DaysPerYear)).ToList());
}

public sealed record ListLeaveTypesQuery(string Company) : IQuery<Result<IReadOnlyList<LeaveTypeDto>>>;

public sealed class ListLeaveTypesHandler(IReadRepository<LeaveType> types, CompanyDirectory companies)
    : IQueryHandler<ListLeaveTypesQuery, Result<IReadOnlyList<LeaveTypeDto>>>
{
    public async ValueTask<Result<IReadOnlyList<LeaveTypeDto>>> Handle(ListLeaveTypesQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<Core.CompanyAggregate.CompanyCopy, IReadOnlyList<LeaveTypeDto>>();
        var list = await types.ListAsync(new LeaveTypesOfCompanySpec(company.Value.Code), ct);
        return Result<IReadOnlyList<LeaveTypeDto>>.Success([.. list.Select(LeaveTypeDto.From)]);
    }
}

public sealed record CreateLeaveTypeCommand(string Company, string Code, LeaveTypeInput Input) : ICommand<Result<LeaveTypeDto>>;

public sealed class CreateLeaveTypeHandler(IRepository<LeaveType> types, CompanyDirectory companies)
    : ICommandHandler<CreateLeaveTypeCommand, Result<LeaveTypeDto>>
{
    public async ValueTask<Result<LeaveTypeDto>> Handle(CreateLeaveTypeCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<Core.CompanyAggregate.CompanyCopy, LeaveTypeDto>();
        var type = LeaveType.Create(company.Value.Code, command.Code, command.Input.ToDetails());
        if (await types.FirstOrDefaultAsync(new LeaveTypeByCodeSpec(type.CompanyCode, type.Code), ct) is not null)
            return Result<LeaveTypeDto>.Conflict($"The leave type {type.Code} already exists in {type.CompanyCode}.");
        await types.AddAsync(type, ct);
        return LeaveTypeDto.From(type);
    }
}

public sealed record UpdateLeaveTypeCommand(string Company, string Code, int Version, LeaveTypeInput Input, bool IsActive) : ICommand<Result<LeaveTypeDto>>;

public sealed class UpdateLeaveTypeHandler(IRepository<LeaveType> types) : ICommandHandler<UpdateLeaveTypeCommand, Result<LeaveTypeDto>>
{
    public async ValueTask<Result<LeaveTypeDto>> Handle(UpdateLeaveTypeCommand command, CancellationToken ct)
    {
        var type = await types.FirstOrDefaultAsync(new LeaveTypeByCodeSpec(command.Company.Trim().ToUpperInvariant(), command.Code.Trim().ToUpperInvariant()), ct);
        if (type is null) return Result<LeaveTypeDto>.NotFound($"There is no leave type {command.Code} in {command.Company}.");
        if (type.Version != command.Version) return Result<LeaveTypeDto>.Conflict(Stale.Message($"The leave type {type.Code}"));
        type.Update(command.Input.ToDetails(), command.IsActive);
        await types.UpdateAsync(type, ct);
        return LeaveTypeDto.From(type);
    }
}

/// <param name="DaysOff">Weekdays as numbers: 0 is Sunday, 5 is Friday, 6 is Saturday.</param>
public sealed record LeaveSettingsDto(string CompanyCode, IReadOnlyList<int> DaysOff, int Version);

public sealed record GetLeaveSettingsQuery(string Company) : IQuery<Result<LeaveSettingsDto>>;

public sealed class GetLeaveSettingsHandler(IReadRepository<LeaveSettings> settings, CompanyDirectory companies)
    : IQueryHandler<GetLeaveSettingsQuery, Result<LeaveSettingsDto>>
{
    public async ValueTask<Result<LeaveSettingsDto>> Handle(GetLeaveSettingsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<Core.CompanyAggregate.CompanyCopy, LeaveSettingsDto>();
        return await settings.FirstOrDefaultAsync(new LeaveSettingsSpec(company.Value.Code), ct) is { } saved
            ? new LeaveSettingsDto(saved.CompanyCode, [.. saved.DaysOff.Select(d => (int)d)], saved.Version)
            : new LeaveSettingsDto(company.Value.Code, [.. LeaveSettings.DefaultDaysOff.Select(d => (int)d)], 0);
    }
}

public sealed record UpdateLeaveSettingsCommand(string Company, int Version, IReadOnlyList<int> DaysOff) : ICommand<Result<LeaveSettingsDto>>;

public sealed class UpdateLeaveSettingsHandler(IRepository<LeaveSettings> settings, CompanyDirectory companies)
    : ICommandHandler<UpdateLeaveSettingsCommand, Result<LeaveSettingsDto>>
{
    public async ValueTask<Result<LeaveSettingsDto>> Handle(UpdateLeaveSettingsCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<Core.CompanyAggregate.CompanyCopy, LeaveSettingsDto>();
        if (command.DaysOff.Any(d => d is < 0 or > 6)) return Result<LeaveSettingsDto>.Invalid(new ValidationError("daysOff", "A weekday is 0 (Sunday) to 6 (Saturday)."));
        var days = command.DaysOff.Select(d => (DayOfWeek)d).ToList();

        var saved = await settings.FirstOrDefaultAsync(new LeaveSettingsSpec(company.Value.Code), ct);
        if (saved is null)
        {
            if (command.Version != 0) return Result<LeaveSettingsDto>.Conflict(Stale.Message("The leave settings"));
            saved = await settings.AddAsync(LeaveSettings.Create(company.Value.Code, days), ct);
        }
        else
        {
            if (saved.Version != command.Version) return Result<LeaveSettingsDto>.Conflict(Stale.Message("The leave settings"));
            saved.Update(days);
            await settings.UpdateAsync(saved, ct);
        }
        return new LeaveSettingsDto(saved.CompanyCode, [.. saved.DaysOff.Select(d => (int)d)], saved.Version);
    }
}

public sealed record HolidayDto(DateOnly Date, string NameEn, string NameAr);

public sealed record ListHolidaysQuery(string Company, int Year) : IQuery<Result<IReadOnlyList<HolidayDto>>>;

public sealed class ListHolidaysHandler(IReadRepository<PublicHoliday> holidays, CompanyDirectory companies)
    : IQueryHandler<ListHolidaysQuery, Result<IReadOnlyList<HolidayDto>>>
{
    public async ValueTask<Result<IReadOnlyList<HolidayDto>>> Handle(ListHolidaysQuery query, CancellationToken ct)
    {
        if (query.Year is < 2000 or > 2200) return Result<IReadOnlyList<HolidayDto>>.Invalid(new ValidationError("year", "The year is 2000 to 2200."));
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<Core.CompanyAggregate.CompanyCopy, IReadOnlyList<HolidayDto>>();
        var list = await holidays.ListAsync(new HolidaysOfCompanySpec(company.Value.Code, new DateOnly(query.Year, 1, 1), new DateOnly(query.Year, 12, 31)), ct);
        return Result<IReadOnlyList<HolidayDto>>.Success([.. list.Select(h => new HolidayDto(h.Date, h.NameEn, h.NameAr))]);
    }
}

public sealed record AddHolidayCommand(string Company, DateOnly Date, string? NameEn, string? NameAr) : ICommand<Result<HolidayDto>>;

public sealed class AddHolidayHandler(IRepository<PublicHoliday> holidays, CompanyDirectory companies) : ICommandHandler<AddHolidayCommand, Result<HolidayDto>>
{
    public async ValueTask<Result<HolidayDto>> Handle(AddHolidayCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<Core.CompanyAggregate.CompanyCopy, HolidayDto>();
        var holiday = PublicHoliday.Create(company.Value.Code, command.Date, command.NameEn, command.NameAr);
        if (await holidays.FirstOrDefaultAsync(new HolidayByDateSpec(holiday.CompanyCode, holiday.Date), ct) is not null)
            return Result<HolidayDto>.Conflict($"{holiday.Date:yyyy-MM-dd} is already a holiday.");
        await holidays.AddAsync(holiday, ct);
        return new HolidayDto(holiday.Date, holiday.NameEn, holiday.NameAr);
    }
}

public sealed record RemoveHolidayCommand(string Company, DateOnly Date) : ICommand<Result>;

public sealed class RemoveHolidayHandler(IRepository<PublicHoliday> holidays) : ICommandHandler<RemoveHolidayCommand, Result>
{
    public async ValueTask<Result> Handle(RemoveHolidayCommand command, CancellationToken ct)
    {
        if (await holidays.FirstOrDefaultAsync(new HolidayByDateSpec(command.Company.Trim().ToUpperInvariant(), command.Date), ct) is not { } holiday)
            return Result.NotFound($"{command.Date:yyyy-MM-dd} is not a holiday of {command.Company}.");
        await holidays.DeleteAsync(holiday, ct);
        return Result.Success();
    }
}

/// <summary>Counts the working days of a period for a company: its weekly days off and its holidays are taken out.</summary>
public sealed class WorkingCalendar(IReadRepository<LeaveSettings> settings, IReadRepository<PublicHoliday> holidays)
{
    public async Task<decimal> DaysAsync(string company, DateOnly from, DateOnly to, bool halfDay, CancellationToken ct)
    {
        var daysOff = (await settings.FirstOrDefaultAsync(new LeaveSettingsSpec(company), ct))?.DaysOff ?? LeaveSettings.DefaultDaysOff;
        var days = (await holidays.ListAsync(new HolidaysOfCompanySpec(company, from, to), ct)).Select(h => h.Date).ToHashSet();
        return LeaveRules.WorkingDays(from, to, [.. daysOff], days, halfDay);
    }
}
