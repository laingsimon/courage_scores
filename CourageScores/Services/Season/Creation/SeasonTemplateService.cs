using System.Diagnostics.CodeAnalysis;
using CourageScores.Common;
using CourageScores.Models.Adapters;
using CourageScores.Models.Cosmos.Season.Creation;
using CourageScores.Models.Dtos;
using CourageScores.Models.Dtos.Division;
using CourageScores.Models.Dtos.Health;
using CourageScores.Models.Dtos.Identity;
using CourageScores.Models.Dtos.Season;
using CourageScores.Models.Dtos.Season.Creation;
using CourageScores.Services.Command;
using CourageScores.Services.Division;
using CourageScores.Services.Health;
using CourageScores.Services.Identity;
using CourageScores.Services.Season.Creation.CompatibilityCheck;
using CourageScores.Services.Team;

namespace CourageScores.Services.Season.Creation;

public class SeasonTemplateService : ISeasonTemplateService
{
    private readonly ICompatibilityCheckFactory _compatibilityCheckFactory;
    private readonly ICachingDivisionService _divisionService;
    private readonly ISeasonProposalStrategy _proposalStrategy;
    private readonly ICachingSeasonService _seasonService;
    private readonly ICachingTeamService _teamService;
    private readonly IGenericDataService<Template, TemplateDto> _underlyingService;
    private readonly IUserService _userService;
    private readonly ISimpleOnewayAdapter<Template, SeasonHealthDto> _healthCheckAdapter;
    private readonly IHealthCheckService _healthCheckService;
    private readonly IAdapter<Template, TemplateDto> _templateAdapter;
    private readonly IAccessService _accessService;

    public SeasonTemplateService(
        IGenericDataService<Template, TemplateDto> underlyingService,
        IUserService userService,
        ICachingSeasonService seasonService,
        ICachingDivisionService divisionService,
        ICompatibilityCheckFactory compatibilityCheckFactory,
        ISeasonProposalStrategy proposalStrategy,
        ICachingTeamService teamService,
        ISimpleOnewayAdapter<Template, SeasonHealthDto> healthCheckAdapter,
        IHealthCheckService healthCheckService,
        IAdapter<Template, TemplateDto> templateAdapter,
        IAccessService accessService)
    {
        _underlyingService = underlyingService;
        _userService = userService;
        _seasonService = seasonService;
        _divisionService = divisionService;
        _compatibilityCheckFactory = compatibilityCheckFactory;
        _proposalStrategy = proposalStrategy;
        _teamService = teamService;
        _healthCheckAdapter = healthCheckAdapter;
        _healthCheckService = healthCheckService;
        _templateAdapter = templateAdapter;
        _accessService = accessService;
    }

    public async Task<ActionResultDto<List<ActionResultDto<TemplateDto>>>> GetForSeason(Guid seasonId, CancellationToken token)
    {
        var user = await _userService.GetUser(token);
        if (user == null)
        {
            return Error<List<ActionResultDto<TemplateDto>>>("Not logged in");
        }

        var userAccessContext = UserAccessContext.ForSeason(seasonId);
        if (!await _accessService.HasAccess(user, AccessOption.ManageGames, userAccessContext, token) && !await _accessService.HasAccess(user, AccessOption.ManageSeasonTemplates, userAccessContext, token))
        {
            return Error<List<ActionResultDto<TemplateDto>>>("Not permitted");
        }

        var season = await _seasonService.Get(seasonId, token);
        if (season == null)
        {
            return Error<List<ActionResultDto<TemplateDto>>>("Season not found");
        }

        var context = await CreateContext(season, new ProposalRequestDto(), token);
        var checks = _compatibilityCheckFactory.CreateChecks();

        return new ActionResultDto<List<ActionResultDto<TemplateDto>>>
        {
            Success = true,
            Result = await _underlyingService.GetAll(token).SelectAsync(async template =>
            {
                var compatible = await checks.Check(template, context, token);
                compatible.Result = template;
                return compatible;
            }).ToList(),
        };
    }

    public async Task<ActionResultDto<ProposalResultDto>> ProposeForSeason(ProposalRequestDto request, CancellationToken token)
    {
        var user = await _userService.GetUser(token);
        if (user == null)
        {
            return Error<ProposalResultDto>("Not logged in");
        }

        var userAccessContext = UserAccessContext.ForSeason(request.SeasonId);
        if (!await _accessService.HasAccess(user, AccessOption.ManageGames, userAccessContext, token))
        {
            return Error<ProposalResultDto>("Not permitted");
        }

        var season = await _seasonService.Get(request.SeasonId, token);
        if (season == null)
        {
            return Error<ProposalResultDto>("Season not found");
        }

        var template = await Get(request.TemplateId, token);
        if (template == null)
        {
            return Error<ProposalResultDto>("Template not found");
        }

        try
        {
            var context = await CreateContext(season, request, token);
            return await _proposalStrategy.ProposeFixtures(context, template, token);
        }
        catch (Exception exc)
        {
            return Error<ProposalResultDto>(exc.Message);
        }
    }

    public async Task<ActionResultDto<SeasonHealthCheckResultDto>> GetTemplateHealth(EditTemplateDto templateDto, CancellationToken token)
    {
        var context = UserAccessContext.None();
        var user = await _userService.GetUser(token);
        if (user == null)
        {
            return Error<SeasonHealthCheckResultDto>("Not logged in");
        }

        if (!await _accessService.HasAccess(user, AccessOption.ManageSeasonTemplates, context, token))
        {
            return Error<SeasonHealthCheckResultDto>("Not permitted");
        }

        return new ActionResultDto<SeasonHealthCheckResultDto>
        {
            Success = true,
            Result = await _healthCheckService.Check(
                await _healthCheckAdapter.Adapt(
                    await _templateAdapter.Adapt(templateDto, context, token),
                    context,
                    token),
                token),
        };
    }

    private async Task<TemplateMatchContext> CreateContext(SeasonDto season, ProposalRequestDto request, CancellationToken token)
    {
        var divisions = await season.Divisions
            .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .SelectAsync(d =>
                _divisionService.GetDivisionData(
                    new DivisionDataFilter { DivisionId = { d.Id }, SeasonId = season.Id, ExcludeProposals = true },
                    token))
            .ToList();

        var teamsInSeason = await _teamService.GetTeamsForSeason(season.Id, token).ToList();
        var teams = teamsInSeason
            .Where(t => t.Seasons.Any(ts => ts.SeasonId == season.Id && ts.Deleted == null))
            .GroupBy(t => t.Seasons.SingleOrDefault(ts => ts.SeasonId == season.Id && ts.Deleted == null)!.DivisionId)
            .ToDictionary(g => g.Key, g => g.ToArray());

        return new TemplateMatchContext(season, divisions, teams, request.PlaceholderMappings);
    }

    private static ActionResultDto<T> Error<T>(string error)
    {
        return new ActionResultDto<T>
        {
            Success = false,
            Errors =
            {
                error,
            },
        };
    }

    #region delegating members

    [ExcludeFromCodeCoverage]
    public Task<TemplateDto?> Get(Guid id, CancellationToken token)
    {
        return _underlyingService.Get(id, token);
    }

    [ExcludeFromCodeCoverage]
    public IAsyncEnumerable<TemplateDto> GetAll(CancellationToken token)
    {
        return _underlyingService.GetAll(token);
    }

    [ExcludeFromCodeCoverage]
    public IAsyncEnumerable<TemplateDto> GetWhere(string query, CancellationToken token)
    {
        return _underlyingService.GetWhere(query, token);
    }

    [ExcludeFromCodeCoverage]
    public Task<ActionResultDto<TemplateDto>> Upsert<TOut>(Guid? id, IUpdateCommand<Template, TOut> updateCommand,
        CancellationToken token)
    {
        return _underlyingService.Upsert(id, updateCommand, token);
    }

    [ExcludeFromCodeCoverage]
    public Task<ActionResultDto<TemplateDto>> Delete(Guid id, CancellationToken token)
    {
        return _underlyingService.Delete(id, token);
    }

    #endregion
}
