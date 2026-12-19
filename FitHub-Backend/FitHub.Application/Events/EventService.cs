using System.Globalization;
using FitHub.Domain.Entities;

namespace FitHub.Application.Events;

public class EventService(IEventRepository repository)
{
    public static DateTime NowEthiopia() => DateTime.UtcNow.AddHours(3);

    public async Task<List<EventDto>> GetPublicAsync(CancellationToken cancellationToken)
    {
        var now = NowEthiopia();
        var events = await repository.GetPublicAsync(now, cancellationToken);
        return events.Select(e => ToDto(e, now)).ToList();
    }

    public async Task<EventDto?> GetPublicByIdAsync(int id, CancellationToken cancellationToken)
    {
        var now = NowEthiopia();
        var ev = await repository.GetPublicByIdAsync(id, now, cancellationToken);
        return ev is null ? null : ToDto(ev, now);
    }

    public async Task<List<AdminEventDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var now = NowEthiopia();
        var events = await repository.GetAllAsync(cancellationToken);
        return events.Select(e => ToAdminDto(e, now)).ToList();
    }

    public async Task<EventActionResult<AdminEventDto>> CreateAsync(
        SaveEventRequest request,
        CancellationToken cancellationToken)
    {
        var now = NowEthiopia();
        var errors = new Dictionary<string, string[]>();

        var title = request.Title?.Trim() ?? string.Empty;
        var description = request.Description?.Trim() ?? string.Empty;
        var place = string.IsNullOrWhiteSpace(request.Place) ? null : request.Place.Trim();

        if (!TryParseDateTime(request.StartDate, request.StartTime, "startDate", "startTime",
                "Please choose a valid start date.", "Please choose a valid start time.", errors, out var startsAt))
        {
            // errors populated
        }

        if (!TryParseDateTime(request.EndDate, request.EndTime, "endDate", "endTime",
                "Please choose a valid end date.", "Please choose a valid end time.", errors, out var endsAt))
        {
            // errors populated
        }

        if (startsAt.HasValue && startsAt.Value < now)
        {
            errors["startDate"] = ["The event cannot start in the past."];
        }

        if (startsAt.HasValue && endsAt.HasValue && endsAt.Value <= startsAt.Value)
        {
            errors["endDate"] = ["The end must be after the start."];
        }

        if (errors.Count > 0)
        {
            return new(EventActionStatus.InvalidInput, ValidationErrors: errors);
        }

        var utcNow = DateTime.UtcNow;
        var ev = new Event
        {
            Title = title,
            Description = description,
            Place = place,
            StartsAt = DateTime.SpecifyKind(startsAt!.Value, DateTimeKind.Unspecified),
            EndsAt = DateTime.SpecifyKind(endsAt!.Value, DateTimeKind.Unspecified),
            IsCancelled = false,
            CreatedAtUtc = utcNow,
            UpdatedAtUtc = utcNow
        };

        await repository.AddAsync(ev, cancellationToken);
        return new(EventActionStatus.Success, ToAdminDto(ev, now));
    }

    public async Task<EventActionResult<AdminEventDto>> UpdateAsync(
        int id,
        SaveEventRequest request,
        CancellationToken cancellationToken)
    {
        var ev = await repository.GetByIdAsync(id, cancellationToken);
        if (ev is null)
        {
            return new(EventActionStatus.NotFound, ErrorMessage: "Event not found.");
        }

        var now = NowEthiopia();
        var status = ComputeStatus(ev, now);

        if (status == "Cancelled")
        {
            return new(EventActionStatus.Conflict, ErrorMessage: "This event is cancelled and cannot be edited.");
        }

        if (status == "Ended")
        {
            return new(EventActionStatus.Conflict, ErrorMessage: "This event has already ended and cannot be edited.");
        }

        var errors = new Dictionary<string, string[]>();

        TryParseDateTime(request.StartDate, request.StartTime, "startDate", "startTime",
            "Please choose a valid start date.", "Please choose a valid start time.", errors, out var startsAt);

        TryParseDateTime(request.EndDate, request.EndTime, "endDate", "endTime",
            "Please choose a valid end date.", "Please choose a valid end time.", errors, out var endsAt);

        if (status == "Ongoing")
        {
            if (startsAt.HasValue && startsAt.Value != ev.StartsAt)
            {
                errors["startDate"] = ["The start time of a running event cannot be changed."];
            }

            if (endsAt.HasValue && endsAt.Value <= now)
            {
                errors["endDate"] = ["The end must be later than the current time."];
            }
        }
        else // Upcoming
        {
            if (startsAt.HasValue && startsAt.Value < now)
            {
                errors["startDate"] = ["The event cannot start in the past."];
            }
        }

        if (startsAt.HasValue && endsAt.HasValue && endsAt.Value <= startsAt.Value)
        {
            errors["endDate"] = ["The end must be after the start."];
        }

        if (errors.Count > 0)
        {
            return new(EventActionStatus.InvalidInput, ValidationErrors: errors);
        }

        ev.Title = request.Title!.Trim();
        ev.Description = request.Description!.Trim();
        ev.Place = string.IsNullOrWhiteSpace(request.Place) ? null : request.Place.Trim();
        ev.StartsAt = DateTime.SpecifyKind(startsAt!.Value, DateTimeKind.Unspecified);
        ev.EndsAt = DateTime.SpecifyKind(endsAt!.Value, DateTimeKind.Unspecified);
        ev.UpdatedAtUtc = DateTime.UtcNow;

        await repository.SaveAsync(cancellationToken);
        return new(EventActionStatus.Success, ToAdminDto(ev, now));
    }

    public async Task<EventActionResult<AdminEventDto>> CancelAsync(
        int id,
        CancellationToken cancellationToken)
    {
        var ev = await repository.GetByIdAsync(id, cancellationToken);
        if (ev is null)
        {
            return new(EventActionStatus.NotFound, ErrorMessage: "Event not found.");
        }

        var now = NowEthiopia();
        var status = ComputeStatus(ev, now);

        if (status == "Cancelled")
        {
            return new(EventActionStatus.Conflict, ErrorMessage: "This event is already cancelled.");
        }

        if (status == "Ended")
        {
            return new(EventActionStatus.Conflict, ErrorMessage: "This event has already ended.");
        }

        ev.IsCancelled = true;
        ev.UpdatedAtUtc = DateTime.UtcNow;
        await repository.SaveAsync(cancellationToken);

        return new(EventActionStatus.Success, ToAdminDto(ev, now));
    }

    public async Task<EventActionResult<object?>> DeleteAsync(
        int id,
        CancellationToken cancellationToken)
    {
        var ev = await repository.GetByIdAsync(id, cancellationToken);
        if (ev is null)
        {
            return new(EventActionStatus.NotFound, ErrorMessage: "Event not found.");
        }

        var now = NowEthiopia();
        var status = ComputeStatus(ev, now);

        if (status != "Upcoming")
        {
            return new(EventActionStatus.Conflict,
                ErrorMessage: "Only events that have not started can be deleted. You can cancel it instead.");
        }

        await repository.DeleteAsync(ev, cancellationToken);
        return new(EventActionStatus.Success);
    }

    private static bool TryParseDateTime(
        string? dateStr,
        string? timeStr,
        string dateKey,
        string timeKey,
        string dateError,
        string timeError,
        Dictionary<string, string[]> errors,
        out DateTime? result)
    {
        result = null;
        var hasDate = DateOnly.TryParseExact(
            dateStr?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date);
        if (!hasDate)
        {
            errors[dateKey] = [dateError];
        }

        var hasTime = TimeOnly.TryParseExact(
            timeStr?.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time);
        if (!hasTime)
        {
            errors[timeKey] = [timeError];
        }

        if (hasDate && hasTime)
        {
            result = date.ToDateTime(time);
            return true;
        }

        return false;
    }

    private static string ComputeStatus(Event ev, DateTime nowEthiopia)
    {
        if (ev.IsCancelled)
        {
            return "Cancelled";
        }
        if (nowEthiopia < ev.StartsAt)
        {
            return "Upcoming";
        }
        if (nowEthiopia < ev.EndsAt)
        {
            return "Ongoing";
        }
        return "Ended";
    }

    private static EventDto ToDto(Event ev, DateTime nowEthiopia) => new(
        ev.Id,
        ev.Title,
        ev.Description,
        ev.Place,
        ev.StartsAt.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
        ev.EndsAt.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
        ev.StartsAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        ev.StartsAt.ToString("HH:mm", CultureInfo.InvariantCulture),
        ev.EndsAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        ev.EndsAt.ToString("HH:mm", CultureInfo.InvariantCulture),
        ComputeStatus(ev, nowEthiopia));

    private static AdminEventDto ToAdminDto(Event ev, DateTime nowEthiopia)
    {
        var status = ComputeStatus(ev, nowEthiopia);
        return new(
            ev.Id,
            ev.Title,
            ev.Description,
            ev.Place,
            ev.StartsAt.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
            ev.EndsAt.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
            ev.StartsAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ev.StartsAt.ToString("HH:mm", CultureInfo.InvariantCulture),
            ev.EndsAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ev.EndsAt.ToString("HH:mm", CultureInfo.InvariantCulture),
            status,
            CanEdit: status is "Upcoming" or "Ongoing",
            CanCancel: status is "Upcoming" or "Ongoing",
            CanDelete: status == "Upcoming",
            ev.IsCancelled,
            ev.CreatedAtUtc,
            ev.UpdatedAtUtc);
    }
}
