using Microsoft.AspNetCore.Mvc;
using TeamTaskApi.Dtos;
using TeamTaskApi.Services;

namespace TeamTaskApi.Controllers;

[ApiController]
[Route("api/reports")]
public class ReportsController : ControllerBase
{
    private readonly ReportService _reportService;

    public ReportsController(ReportService reportService)
    {
        _reportService = reportService;
    }

    [HttpGet("workload")]
    public async Task<ActionResult<IReadOnlyList<UserWorkloadReportItem>>> GetWorkloadReport()
    {
        var report = await _reportService.GetWorkloadReportAsync();
        return Ok(report);
    }
}
