using System;
using System.Collections.Generic;
using System.Linq;
using MyWorksheet.Website.Server.Models;

namespace MyWorksheet.Website.Server.Util.WorksheetItemUtil;

public static class MergeReporter
{
    public static MergeReport MergeReport(int fromTime, int toTime,
        MyworksheetContext db, Guid idWorksheet,
        DateTimeOffset dateOfAction, short dateOfActionOffset)
    {
        var from = AtLocalTime(dateOfAction, dateOfActionOffset, fromTime);
        var to = AtLocalTime(dateOfAction, dateOfActionOffset, toTime);
        return MergeReport(from, to, db, idWorksheet);
    }

    public static MergeReport MergeReport(DateTimeOffset fromTime, DateTimeOffset toTime,
        MyworksheetContext db, Guid idWorksheet)
    {
        var wsItems = db.WorksheetItems
            .Where(f => f.IdWorksheet == idWorksheet)
            .ToArray();
        return MergeReport(fromTime, toTime, wsItems);
    }

    public static MergeReport MergeReport(DateTimeOffset fromTime, DateTimeOffset toTime, IEnumerable<WorksheetItem> onItems)
    {
        if (fromTime >= toTime)
        {
            return new MergeReport { Overlapping = Array.Empty<WorksheetItem>() };
        }

        var overlapping = onItems
            .Select(f => new
            {
                WsItem = f,
                FromTime = AtLocalTime(f.DateOfAction, f.DateOfActionOffset, f.FromTime),
                ToTime = AtLocalTime(f.DateOfAction, f.DateOfActionOffset, f.ToTime)
            })
            .Where(e => e.FromTime < toTime && e.ToTime > fromTime)
            .Select(e => e.WsItem)
            .ToArray();

        return new MergeReport { Overlapping = overlapping };
    }

    private static DateTimeOffset AtLocalTime(DateTimeOffset dateOfAction, short offsetMinutes, int minutes)
    {
        var offset = TimeSpan.FromMinutes(offsetMinutes);
        return new DateTimeOffset(dateOfAction.ToOffset(offset).Date, offset).AddMinutes(minutes);
    }
}

public class MergeReport
{
    public WorksheetItem[] Overlapping { get; set; }
}