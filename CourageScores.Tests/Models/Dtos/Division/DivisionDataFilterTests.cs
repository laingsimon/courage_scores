using System.Globalization;
using CourageScores.Models.Cosmos.Game;
using CourageScores.Models.Dtos.Division;
using CourageScores.Tests.Services;
using NUnit.Framework;
using CosmosGame = CourageScores.Models.Cosmos.Game.Game;

namespace CourageScores.Tests.Models.Dtos.Division;

[TestFixture]
public class DivisionDataFilterTests
{
    private const string MatchingDate = "2001-02-03";
    private const string MisMatchingDate = "2022-02-02";
    private const string MatchingTeamId = "CEA94DFC-F113-4E00-A2DE-870F0F6419D2";
    private const string MisMatchingTeamId = "8DA89BC6-63F0-44E5-80F2-18FF0F5B6035";
    private const string MatchingDivisionId = "E5A05D5C-F5D2-4FB3-A8A9-580B84889118";
    private const string MatchingSeasonId = "4FA6E936-646E-4944-B7C3-7C030BAE42BA";
    private const string MisMatchingDivisionId = "51A70928-3F7D-452B-9957-AB20A74BB08B";
    private const string MisMatchingSeasonId = "98B11721-D449-4CA9-B55F-3F18AB03927D";

    [Test]
    public void IncludeGame_WhenNoFiltersSet_ReturnsTrue()
    {
        var filter = new DivisionDataFilter();
        var game = new CosmosGame();

        var result = filter.IncludeGame(game);

        Assert.That(result, Is.True);
    }

    [Test]
    public void IncludeTournament_WhenNoFiltersSet_ReturnsTrue()
    {
        var filter = new DivisionDataFilter();
        var tournament = new TournamentGame();

        var result = filter.IncludeTournament(tournament);

        Assert.That(result, Is.True);
    }

    [TestCase(MatchingDate, MatchingTeamId, true)]
    [TestCase(MatchingDate, MisMatchingTeamId, false)]
    [TestCase(MisMatchingDate, MatchingTeamId, false)]
    [TestCase(MisMatchingDate, MisMatchingTeamId, false)]
    public void IncludeGame_WithHomeTeamGivenFilters_ReturnsCorrectly(string date, string teamId, bool expectedResult)
    {
        var filter = new DivisionDataFilter
        {
            Date = DateTime.Parse(date, CultureInfo.InvariantCulture),
            TeamId = Guid.Parse(teamId),
        };
        var game = new CosmosGame
        {
            Date = DateTime.Parse(MatchingDate, CultureInfo.InvariantCulture),
            Home = new GameTeam
            {
                Id = Guid.Parse(MatchingTeamId),
            },
            Away = new GameTeam
            {
                Id = Guid.NewGuid(),
            },
        };

        var result = filter.IncludeGame(game);

        Assert.That(result, Is.EqualTo(expectedResult));
    }

    [TestCase(MatchingDate, MatchingTeamId, true)]
    [TestCase(MatchingDate, MisMatchingTeamId, false)]
    [TestCase(MisMatchingDate, MatchingTeamId, false)]
    [TestCase(MisMatchingDate, MisMatchingTeamId, false)]
    public void IncludeGame_WithAwayTeamGivenFilters_ReturnsCorrectly(string date, string teamId, bool expectedResult)
    {
        var filter = new DivisionDataFilter
        {
            Date = DateTime.Parse(date, CultureInfo.InvariantCulture),
            TeamId = Guid.Parse(teamId),
        };
        var game = new CosmosGame
        {
            Date = DateTime.Parse(MatchingDate, CultureInfo.InvariantCulture),
            Home = new GameTeam
            {
                Id = Guid.NewGuid(),
            },
            Away = new GameTeam
            {
                Id = Guid.Parse(MatchingTeamId),
            },
        };

        var result = filter.IncludeGame(game);

        Assert.That(result, Is.EqualTo(expectedResult));
    }

    [TestCase(MatchingDate, MatchingTeamId, true)]
    [TestCase(MatchingDate, MisMatchingTeamId, false)]
    [TestCase(MisMatchingDate, MatchingTeamId, false)]
    [TestCase(MisMatchingDate, MisMatchingTeamId, false)]
    public void IncludeTournament_GivenFilters_ReturnsCorrectly(string date, string teamId, bool expectedResult)
    {
        var filter = new DivisionDataFilter
        {
            Date = DateTime.Parse(date, CultureInfo.InvariantCulture),
            TeamId = Guid.Parse(teamId),
        };
        var tournament = new TournamentGame
        {
            Date = DateTime.Parse(MatchingDate, CultureInfo.InvariantCulture),
            Sides =
            {
                new TournamentSide
                {
                    TeamId = Guid.Parse(MatchingTeamId),
                },
                new TournamentSide(), // side with no teamId
                new TournamentSide // side with mis-matching team id
                {
                    TeamId = Guid.NewGuid(),
                },
            },
        };

        var result = filter.IncludeTournament(tournament);

        Assert.That(result, Is.EqualTo(expectedResult));
    }

    [Test]
    public void Equals_GivenEmptyFilter_ShouldEqualOtherEmptyFilter()
    {
        var filter1 = new DivisionDataFilter();
        var filter2 = new DivisionDataFilter();

        var equals = filter1.Equals(filter2);

        Assert.That(equals, Is.True);
    }

    [TestCase(MatchingDate, MatchingTeamId, MatchingDivisionId, MatchingSeasonId, true)]
    [TestCase(MatchingDate, MatchingTeamId, MatchingDivisionId, MisMatchingSeasonId, false)]
    [TestCase(MatchingDate, MatchingTeamId, MisMatchingDivisionId, MatchingSeasonId, false)]
    [TestCase(MatchingDate, MisMatchingTeamId, MatchingDivisionId, MatchingSeasonId, false)]
    [TestCase(MisMatchingDate, MatchingTeamId, MatchingDivisionId, MatchingSeasonId, false)]
    [TestCase(MatchingDate, MatchingTeamId, MatchingDivisionId, null, false)]
    [TestCase(MatchingDate, MatchingTeamId, null, MatchingSeasonId, false)]
    [TestCase(MatchingDate, null, MatchingDivisionId, MatchingSeasonId, false)]
    [TestCase(null, MatchingTeamId, MatchingDivisionId, MatchingSeasonId, false)]
    public void Equals_GivenProperties_ShouldCorrectlyEqualOtherFilter(string? date, string? teamId, string? divisionId, string? seasonId, bool expectedEquals)
    {
        var filter1 = new DivisionDataFilter
        {
            Date = date == null ? null : DateTime.Parse(date, CultureInfo.InvariantCulture),
            TeamId = teamId == null ? null : Guid.Parse(teamId),
            SeasonId = seasonId == null ? null : Guid.Parse(seasonId),
        };
        if (divisionId != null)
        {
            filter1.DivisionId.Add(Guid.Parse(divisionId));
        }
        var filter2 = new DivisionDataFilter
        {
            Date = DateTime.Parse(MatchingDate, CultureInfo.InvariantCulture),
            DivisionId = { Guid.Parse(MatchingDivisionId) },
            SeasonId = Guid.Parse(MatchingSeasonId),
            TeamId = Guid.Parse(MatchingTeamId),
        };

        var equals = filter1.Equals(filter2);

        Assert.That(equals, Is.EqualTo(expectedEquals));
    }

    [TestCase(true, true)]
    [TestCase(false, false)]
    public void IncludeDate_WhenDateIsBeforeSeasonStart_ReturnsCorrectly(bool ignoreDates, bool expectedResult)
    {
        var season = new SeasonDtoBuilder()
            .WithDates(new DateTime(2001, 02, 03), new DateTime(2002, 03, 04))
            .Build();
        var filter = new DivisionDataFilter
        {
            IgnoreDates = ignoreDates,
            SeasonId = season.Id,
        };

        var result = filter.IncludeDate(season.StartDate.AddDays(-1), season);

        Assert.That(result, Is.EqualTo(expectedResult));
    }

    [TestCase(true, true)]
    [TestCase(false, false)]
    public void IncludeDate_WhenDateIsAfterSeasonEnd_ReturnsCorrectly(bool ignoreDates, bool expectedResult)
    {
        var season = new SeasonDtoBuilder()
            .WithDates(new DateTime(2001, 02, 03), new DateTime(2002, 03, 04))
            .Build();
        var filter = new DivisionDataFilter
        {
            IgnoreDates = ignoreDates,
            SeasonId = season.Id,
        };

        var result = filter.IncludeDate(season.EndDate.AddDays(1), season);

        Assert.That(result, Is.EqualTo(expectedResult));
    }

    [TestCase(true, true)]
    [TestCase(false, true)]
    public void IncludeDate_WhenDateIsSameAsSeasonStart_ReturnsCorrectly(bool ignoreDates, bool expectedResult)
    {
        var season = new SeasonDtoBuilder()
            .WithDates(new DateTime(2001, 02, 03), new DateTime(2002, 03, 04))
            .Build();
        var filter = new DivisionDataFilter
        {
            IgnoreDates = ignoreDates,
            SeasonId = season.Id,
        };

        var result = filter.IncludeDate(season.StartDate, season);

        Assert.That(result, Is.EqualTo(expectedResult));
    }

    [TestCase(true, true)]
    [TestCase(false, true)]
    public void IncludeDate_WhenDateIsSameAsSeasonEnd_ReturnsCorrectly(bool ignoreDates, bool expectedResult)
    {
        var season = new SeasonDtoBuilder()
            .WithDates(new DateTime(2001, 02, 03), new DateTime(2002, 03, 04))
            .Build();
        var filter = new DivisionDataFilter
        {
            IgnoreDates = ignoreDates,
            SeasonId = season.Id,
        };

        var result = filter.IncludeDate(season.EndDate, season);

        Assert.That(result, Is.EqualTo(expectedResult));
    }

    [TestCase(true, true)]
    [TestCase(false, true)]
    public void IncludeDate_WhenDateIsBetweenSeasonStartAndEnd_ReturnsCorrectly(bool ignoreDates, bool expectedResult)
    {
        var season = new SeasonDtoBuilder()
            .WithDates(new DateTime(2001, 02, 03), new DateTime(2002, 03, 04))
            .Build();
        var filter = new DivisionDataFilter
        {
            IgnoreDates = ignoreDates,
            SeasonId = season.Id,
        };

        var result = filter.IncludeDate(season.StartDate.AddDays(2), season);

        Assert.That(result, Is.EqualTo(expectedResult));
    }
}
