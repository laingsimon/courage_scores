using System.Runtime.CompilerServices;
using CourageScores.Common;
using CourageScores.Models.Cosmos.Game;
using CourageScores.Models.Dtos;
using CourageScores.Models.Dtos.Division;
using CourageScores.Models.Dtos.Identity;
using CourageScores.Models.Dtos.Season;
using CourageScores.Models.Dtos.Team;
using CourageScores.Services.Identity;
using CosmosGame = CourageScores.Models.Cosmos.Game.Game;

namespace CourageScores.Models.Adapters.Division;

public class DivisionFixtureDateAdapter : IDivisionFixtureDateAdapter
{
    private readonly IDivisionFixtureAdapter _divisionFixtureAdapter;
    private readonly IDivisionTournamentFixtureDetailsAdapter _divisionTournamentFixtureDetailsAdapter;
    private readonly IAccessService _accessService;
    private readonly IUserService _userService;

    public DivisionFixtureDateAdapter(
        IUserService userService,
        IDivisionFixtureAdapter divisionFixtureAdapter,
        IDivisionTournamentFixtureDetailsAdapter divisionTournamentFixtureDetailsAdapter,
        IAccessService accessService)
    {
        _userService = userService;
        _divisionFixtureAdapter = divisionFixtureAdapter;
        _divisionTournamentFixtureDetailsAdapter = divisionTournamentFixtureDetailsAdapter;
        _accessService = accessService;
    }

    public async Task<DivisionFixtureDateDto> Adapt(
        DateTime date,
        IReadOnlyCollection<CosmosGame> gamesForDate,
        IReadOnlyCollection<TournamentGame> tournamentGamesForDate,
        IReadOnlyCollection<FixtureDateNoteDto> notesForDate,
        IReadOnlyCollection<TeamDto> teams,
        IReadOnlyCollection<CosmosGame> otherFixturesForDate,
        bool includeProposals,
        IReadOnlyDictionary<Guid, DivisionDto?> teamIdToDivisionLookup,
        SeasonDto season,
        IReadOnlyCollection<Guid> divisionIds,
        UserAccessContext userAccessContext,
        CancellationToken token)
    {
        var user = await _userService.GetUser(token);
        var context = divisionIds.Count == 1
            ? UserAccessContext.ForDivision(season.Id, divisionIds.Single())
            : UserAccessContext.ForSeason(season.Id);
        var canCreateTournaments = await _accessService.HasAccess(user, AccessOption.ManageTournaments, context, token);
        var includeFixtureProposals = !tournamentGamesForDate.Any() && includeProposals;

        return new DivisionFixtureDateDto
        {
            Date = date,
            Fixtures = (await FixturesPerDate(gamesForDate, season, teams, includeFixtureProposals, otherFixturesForDate, teamIdToDivisionLookup, token).ToList())
                .OrderBy(f => f.HomeTeam.Name, StringComparer.OrdinalIgnoreCase).ToList(),
            TournamentFixtures = await TournamentFixturesPerDate(tournamentGamesForDate, teams, canCreateTournaments && gamesForDate.Count == 0 && includeProposals, userAccessContext, token)
                .OrderByAsync(f => f.Address).ToList(),
            Notes = notesForDate.ToList(),
        };
    }

    private async IAsyncEnumerable<DivisionFixtureDto> FixturesPerDate(
        IEnumerable<CosmosGame> games,
        SeasonDto season,
        IReadOnlyCollection<TeamDto> teams,
        bool includeFixtureProposals,
        IReadOnlyCollection<CosmosGame> otherFixturesForDate,
        IReadOnlyDictionary<Guid, DivisionDto?> teamIdToDivisionLookup,
        [EnumeratorCancellation] CancellationToken token)
    {
        var remainingTeams = teams.ToDictionary(t => t.Id);
        var hasKnockout = false;

        foreach (var game in games)
        {
            remainingTeams.Remove(game.Home.Id);
            remainingTeams.Remove(game.Away.Id);
            hasKnockout = hasKnockout || game.IsKnockout;
            var homeDivision = teamIdToDivisionLookup.GetValueOrDefault(game.Home.Id);
            var awayDivision = teamIdToDivisionLookup.GetValueOrDefault(game.Away.Id);

            yield return await _divisionFixtureAdapter.Adapt(
                game,
                season,
                teams.SingleOrDefault(t => t.Id == game.Home.Id),
                teams.SingleOrDefault(t => t.Id == game.Away.Id),
                homeDivision,
                awayDivision,
                token);
        }

        if (!includeFixtureProposals)
        {
            yield break;
        }

        foreach (var remainingTeam in remainingTeams.Values)
        {
            var addressInUse = otherFixturesForDate.Where(f => f.Address == remainingTeam.AddressOrName()).ToArray();
            var division = teamIdToDivisionLookup.GetValueOrDefault(remainingTeam.Id);
            yield return await _divisionFixtureAdapter.ForUnselectedTeam(remainingTeam, hasKnockout, addressInUse, division, token);
        }
    }

    private async IAsyncEnumerable<DivisionTournamentFixtureDetailsDto> TournamentFixturesPerDate(
        IReadOnlyCollection<TournamentGame> tournamentGames,
        IReadOnlyCollection<TeamDto> teams,
        bool includePossibleVenues,
        UserAccessContext context,
        [EnumeratorCancellation] CancellationToken token)
    {
        var addressesInUse = new HashSet<string>();

        foreach (var game in tournamentGames)
        {
            addressesInUse.Add(game.Address);
            yield return await _divisionTournamentFixtureDetailsAdapter.Adapt(game, context, token);
        }

        if (includePossibleVenues)
        {
            foreach (var teamAddress in teams
                         .Where(t => !addressesInUse.Contains(t.Name))
                         .GroupBy(t => t.AddressOrName())
                         .Where(g => !addressesInUse.Contains(g.Key)))
            {
                yield return await _divisionTournamentFixtureDetailsAdapter.ForUnselectedVenue(teamAddress, context, token);
            }
        }
    }
}
