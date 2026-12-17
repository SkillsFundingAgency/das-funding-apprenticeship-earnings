using Microsoft.AspNetCore.Mvc;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.CompleteProviderOptOutCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.OptOutProviderCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.Infrastructure.Queries;
using SFA.DAS.Funding.ApprenticeshipEarnings.Queries.GetFm36Data;
using SFA.DAS.Funding.ApprenticeshipEarnings.Queries.GetOptedOutProviders;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.InnerApi.Controllers
{
    [ApiController]
    [Route("{ukprn}")]
    public class ProviderEarningsController(IQueryDispatcher queryDispatcher, ICommandDispatcher commandDispatcher, ILogger<ProviderEarningsController> logger) : ControllerBase
    {
        /// <summary>
        /// Gets the ukprns of providers that have earnings stored, are no longer in the opt-in configuration and whose opt-out has not
        /// been completed (FLP-2287 spike, option 2).
        /// </summary>
        [HttpGet("/providers/opted-out")]
        public async Task<IActionResult> GetOptedOutProviders()
        {
            var response = await queryDispatcher.Send<GetOptedOutProvidersRequest, GetOptedOutProvidersResponse>(new GetOptedOutProvidersRequest());
            return Ok(response.Ukprns);
        }

        /// <summary>
        /// Records that the provider has opted out and returns the date from which its earnings are removed (FLP-2287 spike, option 2).
        /// </summary>
        /// <remarks>
        /// The cut-off is fixed by the first call: repeating it returns the same date. It must be called before the provider's
        /// learnings are opted out, as that is what sets the cut-off they use.
        /// </remarks>
        [HttpPost("opt-out")]
        public async Task<IActionResult> OptOutProvider(long ukprn)
        {
            try
            {
                var result = await commandDispatcher.Send<OptOutProviderCommand, OptOutProviderResult>(new OptOutProviderCommand(ukprn));
                return Ok(result);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error opting out provider {Ukprn}", ukprn);
                return StatusCode(500);
            }
        }

        /// <summary>
        /// Marks the provider's opt-out as fully processed (FLP-2287 spike, option 2).
        /// </summary>
        [HttpPost("opt-out/complete")]
        public async Task<IActionResult> CompleteProviderOptOut(long ukprn)
        {
            try
            {
                await commandDispatcher.Send(new CompleteProviderOptOutCommand(ukprn));
                return NoContent();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error completing opt out of provider {Ukprn}", ukprn);
                return StatusCode(500);
            }
        }

        /// <summary>
        /// Gets the fm36 earnings for the provider
        /// </summary>
        /// <remarks>
        /// Although this endpoint is a POST, it is used to retrieve data.
        /// Only earnings for learnings on the DAS funding platform (providers opted in to the new earnings calculation) are returned. If page and pageSize are supplied the results are paged.
        /// </remarks>
        [Route("fm36/{collectionYear}/{collectionPeriod}")]
        [HttpPost]
        public async Task<IActionResult> GetFm36Earnings([FromBody] List<Guid> learningKeys, long ukprn, short collectionYear, byte collectionPeriod, [FromQuery] int? page = null, [FromQuery] int? pageSize = null)
        {
            var request = new GetFm36DataRequest(ukprn, collectionYear, collectionPeriod, learningKeys, page, pageSize);
            var response = await queryDispatcher.Send<GetFm36DataRequest, GetFm36DataResponse>(request);
            return Ok(response);
        }
    }
}
