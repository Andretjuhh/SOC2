using CoreApi.Data;
using Microsoft.EntityFrameworkCore;

namespace CoreApi.Features.Alerts.CrudAlert.DeleteAlerts;

public static class DeleteAlertsHandler
{
    public static async Task<IResult> Handle(
        SOC2DBContext db,
        CancellationToken cancellationToken)
    {
        var deletedCount = await db.Alerts
            .ExecuteDeleteAsync(cancellationToken);

        return Results.Ok(deletedCount);
    }
}
