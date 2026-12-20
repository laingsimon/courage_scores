import {
    api,
    appProps,
    brandingProps,
    cleanUp,
    ErrorState,
    IComponent,
    iocProps,
    relativeUri,
    renderApp,
    TestContext,
    user,
} from '../../helpers/tests.tsx';
import {
    ITournamentContainerProps,
    TournamentContainer,
} from './TournamentContainer.tsx';
import { UserDto } from '../../interfaces/models/dtos/Identity/UserDto.ts';
import { IMatchSaygProps, MatchSayg } from './MatchSayg.tsx';
import { TournamentGameDto } from '../../interfaces/models/dtos/Game/TournamentGameDto.ts';
import {
    ITournamentMatchBuilder,
    sideBuilder,
    tournamentBuilder,
} from '../../helpers/builders/tournaments.ts';
import { matchOptionsBuilder } from '../../helpers/builders/games.ts';
import { PatchTournamentDto } from '../../interfaces/models/dtos/Game/PatchTournamentDto.ts';
import { PatchTournamentRoundDto } from '../../interfaces/models/dtos/Game/PatchTournamentRoundDto.ts';
import { createTemporaryId } from '../../helpers/projection.ts';
import { ITournamentGameApi } from '../../interfaces/apis/ITournamentGameApi.ts';
import { CreateTournamentSaygDto } from '../../interfaces/models/dtos/Game/CreateTournamentSaygDto.ts';
import { IClientActionResultDto } from '../common/IClientActionResultDto.ts';
import { ISaygApi } from '../../interfaces/apis/ISaygApi.ts';
import { UpdateRecordedScoreAsYouGoDto } from '../../interfaces/models/dtos/Game/Sayg/UpdateRecordedScoreAsYouGoDto.ts';
import { RecordedScoreAsYouGoDto } from '../../interfaces/models/dtos/Game/Sayg/RecordedScoreAsYouGoDto.ts';
import { saygBuilder } from '../../helpers/builders/sayg.ts';
import { ENTER_SCORE_BUTTON } from '../../helpers/constants.ts';
import { checkoutWith, keyPad } from '../../helpers/sayg.ts';
import { START_SCORING } from './tournaments.ts';
import { tournamentContainerPropsBuilder } from './tournamentContainerPropsBuilder.ts';
import { BuilderParam } from '../../helpers/builders/builders.ts';
import { TournamentMatchDto } from '../../interfaces/models/dtos/Game/TournamentMatchDto.ts';
import { AccessOption } from '../../interfaces/models/dtos/Identity/AccessOption.ts';

const { mockedUsedNavigate } = vi.hoisted(() => ({
    mockedUsedNavigate: vi.fn(),
}));

vi.mock('react-router', async (importOriginal) => ({
    ...(await importOriginal<typeof import('react-router')>()),
    useNavigate: () => mockedUsedNavigate,
}));

describe('MatchSayg', () => {
    let context: TestContext;
    let reportedError: ErrorState;
    let updatedTournament: TournamentGameDto | null;
    let patchedData: {
        patch: PatchTournamentDto | PatchTournamentRoundDto;
        nestInRound?: boolean;
        saygId?: string;
    }[];
    let tournamentSaved: { preventLoading?: boolean } | null;
    let addedSayg: { id: string; saygRequest: CreateTournamentSaygDto } | null;
    let apiResponse: (() => IClientActionResultDto<TournamentGameDto>) | null =
        null;
    let saygApiResponse: IClientActionResultDto<RecordedScoreAsYouGoDto> | null =
        null;
    let saygDataLookup: { [id: string]: RecordedScoreAsYouGoDto };
    let deletedSayg: { id: string; matchId: string } | null;

    const tournamentApi = api<ITournamentGameApi>({
        async addSayg(id: string, saygRequest: CreateTournamentSaygDto) {
            addedSayg = { id, saygRequest };
            return (
                apiResponse?.() ||
                ({
                    success: true,
                    result: {
                        id: id,
                        type: 'SAYG ADDED',
                        address: '',
                        date: '',
                    },
                } as IClientActionResultDto<TournamentGameDto>)
            );
        },
        async deleteSayg(id: string, matchId: string) {
            deletedSayg = { id, matchId };
            return (
                apiResponse?.() ||
                ({
                    success: true,
                    result: {
                        id,
                        type: 'SAYG DELETED',
                        address: '',
                        date: '',
                    },
                } as IClientActionResultDto<TournamentGameDto>)
            );
        },
    });
    const saygApi = api<ISaygApi>({
        async get(id: string): Promise<RecordedScoreAsYouGoDto | null> {
            return saygDataLookup[id];
        },
        async upsert(data: UpdateRecordedScoreAsYouGoDto) {
            return (
                saygApiResponse ||
                ({
                    success: true,
                    result: Object.assign({}, data) as RecordedScoreAsYouGoDto,
                } as IClientActionResultDto<RecordedScoreAsYouGoDto>)
            );
        },
    });

    async function setTournamentData(newTournamentData: TournamentGameDto) {
        updatedTournament = newTournamentData;
    }

    async function saveTournament(preventLoading?: boolean) {
        tournamentSaved = {
            preventLoading,
        };
        return undefined;
    }

    async function patchData(
        patch: PatchTournamentDto | PatchTournamentRoundDto,
        nestInRound?: boolean,
        saygId?: string,
    ) {
        patchedData.push({ patch, nestInRound, saygId });
    }

    function getHiCheckPatches() {
        return patchedData.filter(
            (p) => (p.patch as PatchTournamentDto).additionalOver100Checkout,
        );
    }

    afterEach(async () => {
        await cleanUp(context);
    });

    beforeEach(() => {
        reportedError = new ErrorState();
        updatedTournament = null;
        patchedData = [];
        tournamentSaved = null;
        addedSayg = null;
        apiResponse = null;
        saygDataLookup = {};
        deletedSayg = null;
        vi.resetAllMocks();
    });

    async function renderComponent(
        containerProps: ITournamentContainerProps,
        props: IMatchSaygProps,
        account?: UserDto,
        path?: string,
    ) {
        context = await renderApp(
            iocProps({ tournamentApi, saygApi }),
            brandingProps(),
            appProps({ account }, reportedError),
            <TournamentContainer {...containerProps}>
                <MatchSayg {...props} />
            </TournamentContainer>,
            '/test',
            path || '/test',
        );
        reportedError.verifyNoError();
    }

    function matchSaygProps(customisations: Partial<IMatchSaygProps>) {
        return {
            match: null!,
            matchOptions: null!,
            matchIndex: 0,
            patchData,
            ...customisations,
        } as IMatchSaygProps;
    }

    function dialog(): IComponent {
        return context.required('.modal-dialog');
    }

    function buildTournament(
        m: BuilderParam<ITournamentMatchBuilder>,
        id?: string,
    ) {
        return tournamentBuilder()
            .round((b) => b.withMatch(m, id))
            .build();
    }

    describe('renders', () => {
        const matchOptions = matchOptionsBuilder().build();
        const sideA = sideBuilder('SIDE A').withPlayer('PLAYER A').build();
        const sideB = sideBuilder('SIDE B').withPlayer('PLAYER B').build();
        const sideC_multiplePlayers = sideBuilder('SIDE C')
            .withPlayer('PLAYER C 1')
            .withPlayer('PLAYER C 2')
            .build();
        const notPermitted: UserDto = user([]);
        const permitted: UserDto = user([
            AccessOption.recordScoresAsYouGo,
            AccessOption.manageTournaments,
        ]);
        const containerProps = new tournamentContainerPropsBuilder({
            saveTournament,
            setTournamentData,
        });
        const sideASideBTournament = tournamentBuilder()
            .round((b) =>
                b.withMatch((m) =>
                    m.sideA(sideA).sideB(sideB).saygId(createTemporaryId()),
                ),
            )
            .build();

        async function renderTournament(
            t: TournamentGameDto,
            a?: UserDto,
            p?: Partial<IMatchSaygProps>,
        ) {
            await renderComponent(
                containerProps.withTournament(t).build(),
                matchSaygProps({
                    match: t.round?.matches![0]!,
                    matchOptions,
                    ...p,
                }),
                a,
            );
        }

        it('shows no sayg links when no players', async () => {
            const tournamentData = buildTournament((m) =>
                m.sideA((s) => s).sideB((s) => s),
            );
            const match = tournamentData.round?.matches![0]!;
            match.sideA!.players = undefined;
            match.sideB!.players = undefined;

            await renderTournament(tournamentData, permitted);

            expect(context.html()).not.toContain('📊');
            expect(context.html()).not.toContain(START_SCORING);
        });

        it('shows no sayg links when no data and not logged in', async () => {
            await renderTournament(sideASideBTournament);

            expect(context.html()).not.toContain('📊');
            expect(context.html()).not.toContain(START_SCORING);
        });

        it('shows no sayg links when no data and not permitted', async () => {
            await renderTournament(sideASideBTournament, notPermitted);

            expect(context.html()).not.toContain('📊');
            expect(context.html()).not.toContain(START_SCORING);
        });

        it('shows no sayg links when no data and sideA not selected', async () => {
            const tournamentData = buildTournament((m) =>
                m.sideB(sideB).saygId(createTemporaryId()),
            );

            await renderTournament(tournamentData);

            expect(context.html()).not.toContain('📊');
            expect(context.html()).not.toContain(START_SCORING);
        });

        it('shows no sayg links when no data and sideB not selected', async () => {
            const tournamentData = buildTournament((m) =>
                m.sideA(sideA).saygId(createTemporaryId()),
            );

            await renderTournament(tournamentData);

            expect(context.html()).not.toContain('📊');
            expect(context.html()).not.toContain(START_SCORING);
        });

        it('shows view sayg link when data and not logged in', async () => {
            await renderTournament(sideASideBTournament, undefined, {
                showViewSayg: true,
            });

            expect(context.html()).not.toContain(START_SCORING);
        });

        it('shows view sayg link when data and not permitted', async () => {
            await renderTournament(sideASideBTournament, notPermitted, {
                showViewSayg: true,
            });

            expect(context.html()).not.toContain(START_SCORING);
        });

        it('shows edit sayg link when data and permitted', async () => {
            await renderTournament(sideASideBTournament, permitted);

            expect(context.html()).toContain(START_SCORING);
        });

        it('shows edit sayg link when no data but single round (superleague)', async () => {
            const tournamentData = buildTournament((m) =>
                m.sideA(sideA).sideB(sideB).saygId(createTemporaryId()),
            );
            tournamentData.singleRound = true;

            await renderTournament(tournamentData, permitted);

            expect(context.html()).toContain(START_SCORING);
        });

        it('shows no edit sayg link when no data and sideA does not have a single player', async () => {
            const tournamentData = buildTournament((m) =>
                m.sideA(sideC_multiplePlayers).sideB(sideB),
            );

            await renderTournament(tournamentData, permitted);

            expect(context.html()).not.toContain('📊');
            expect(context.html()).not.toContain(START_SCORING);
        });

        it('shows no edit sayg link when no data and sideB does not have a single player', async () => {
            const tournamentData = buildTournament((m) =>
                m.sideA(sideA).sideB(sideC_multiplePlayers),
            );

            await renderTournament(tournamentData, permitted);

            expect(context.html()).not.toContain('📊');
            expect(context.html()).not.toContain(START_SCORING);
        });
    });

    describe('interactivity', () => {
        const deleteSaygPrompt =
            'Are you sure you want to delete the sayg data for this match?';
        const clearMatchScorePrompt =
            'Clear match score (to allow scores to be re-recorded?)';
        const matchOptions = matchOptionsBuilder().numberOfLegs(5).build();
        const sideA = sideBuilder('SIDE A').withPlayer('PLAYER A').build();
        const sideB = sideBuilder('SIDE B').withPlayer('PLAYER B').build();
        const teamA = sideBuilder('TEAM A').teamId(createTemporaryId()).build();
        const teamB = sideBuilder('TEAM B').teamId(createTemporaryId()).build();
        const pairA = sideBuilder('PAIR A')
            .withPlayer('PLAYER A 1')
            .withPlayer('PLAYER A 2')
            .build();
        const pairB = sideBuilder('PAIR B')
            .withPlayer('PLAYER B 1')
            .withPlayer('PLAYER B 2')
            .build();
        const permitted: UserDto = user([
            AccessOption.recordScoresAsYouGo,
            AccessOption.manageTournaments,
        ]);
        const permittedWithDebug: UserDto = user([
            AccessOption.recordScoresAsYouGo,
            AccessOption.showDebugOptions,
            AccessOption.manageTournaments,
        ]);
        const containerProps = new tournamentContainerPropsBuilder({
            saveTournament,
            setTournamentData,
        });
        const sideASideBTournament = tournamentBuilder()
            .round((b) => b.withMatch((m) => m.sideA(sideA).sideB(sideB)))
            .build();
        let saygData: RecordedScoreAsYouGoDto;

        function withAddSaygResponse(match: TournamentMatchDto) {
            const saygId = createTemporaryId();
            apiResponse = () => {
                const updatedTournament = tournamentBuilder()
                    .round((b) =>
                        b.withMatch(
                            (m) => m.sideA(sideA).sideB(sideB).saygId(saygId),
                            match.id,
                        ),
                    )
                    .build();
                return {
                    success: true,
                    result: updatedTournament,
                };
            };
            return saygId;
        }

        async function enterScore(score: number, noOfDarts?: number) {
            await keyPad(
                context,
                score.toString().split('').concat(ENTER_SCORE_BUTTON),
            );
            if (noOfDarts) {
                await checkoutWith(context, noOfDarts.toString());
            }
        }

        async function enterFirstPlayerScores(threeDartScores: number[]) {
            let cumulativeScore: number = 0;

            for (const score of threeDartScores) {
                cumulativeScore += score;
                await enterScore(
                    score,
                    cumulativeScore === 501 ? 3 : undefined,
                );
                await enterScore(1); // opponent score
            }
        }

        async function executeSaygScoringTest(
            matchBuilder: BuilderParam<ITournamentMatchBuilder>,
            sideAScores: number[],
            readOnly?: boolean,
        ) {
            const tournamentData = tournamentBuilder()
                .round((b) => b.withMatch(matchBuilder))
                .build();
            const match = tournamentData.round!.matches![0];

            await renderComponent(
                containerProps.withTournament(tournamentData).build(),
                matchSaygProps({ match, matchOptions, readOnly }),
                permitted,
                `/test/#${match.saygId}`,
            );
            await context.button(START_SCORING).click();

            reportedError.verifyNoError();
            await dialog().button(`🎯${match.sideA!.name}`).click();
            patchedData = [];
            await enterFirstPlayerScores(sideAScores);

            reportedError.verifyNoError();
        }

        async function renderTournament(
            t: TournamentGameDto,
            a?: UserDto,
            p?: Partial<IMatchSaygProps>,
            s?: string,
        ) {
            await renderComponent(
                containerProps.withTournament(t).build(),
                matchSaygProps({
                    match: t.round?.matches![0]!,
                    matchOptions,
                    ...p,
                }),
                a,
                s,
            );
        }

        beforeEach(() => {
            saygData = saygBuilder()
                .numberOfLegs(matchOptions.numberOfLegs!)
                .scores(0, 0)
                .yourName(sideA.name!)
                .opponentName(sideB.name)
                .startingScore(501)
                .addTo(saygDataLookup)
                .build();
        });

        it('navigates to live data', async () => {
            const saygId = createTemporaryId();
            const tournamentData = buildTournament((m) =>
                m.sideA(sideA, 1).sideB(sideB, 2).saygId(saygId),
            );

            await renderTournament(tournamentData, undefined, {
                showViewSayg: true,
            });

            const link = relativeUri(`/live/match/?id=${saygId}`);
            const viewLink = context.required('a');
            expect(viewLink.text()).toEqual('📊 1 - 2');
            expect(viewLink.element<HTMLAnchorElement>().href).toEqual(link);
        });

        it('prompts user to save match if no id', async () => {
            const tournamentData = buildTournament((m) =>
                m.noId().sideA(sideA).sideB(sideB),
            );
            await renderTournament(tournamentData, permitted);

            await context.button(START_SCORING).click();

            context.prompts.alertWasShown('Save the tournament first');
            expect(tournamentSaved).toBeNull();
            reportedError.verifyNoError();
        });

        it('saves the tournament before creating data', async () => {
            await renderTournament(sideASideBTournament, permitted);

            await context.button(START_SCORING).click();

            reportedError.verifyNoError();
            context.prompts.alertWasNotShown('');
            expect(tournamentSaved).toEqual({
                preventLoading: true,
            });
        });

        it('creates sayg data for match', async () => {
            const match = sideASideBTournament.round?.matches![0]!;
            const saygId = withAddSaygResponse(match);
            await renderTournament(sideASideBTournament, permitted);

            await context.button(START_SCORING).click();

            reportedError.verifyNoError();
            expect(addedSayg).toEqual({
                id: sideASideBTournament.id,
                saygRequest: {
                    matchOptions,
                    matchId: match.id,
                },
            });
            expect(mockedUsedNavigate).toHaveBeenCalledWith(`/test#${saygId}`);
        });

        it('shows error if unable to create sayg data', async () => {
            await renderTournament(sideASideBTournament, permitted);
            apiResponse = () => ({
                success: false,
                errors: ['SOME ERROR'],
            });

            await context.button(START_SCORING).click();

            reportedError.verifyNoError();
            expect(updatedTournament).toBeNull();
            expect(context.text()).toContain('SOME ERROR');
        });

        it('updates tournament data and shows dialog once data created', async () => {
            const match = sideASideBTournament.round!.matches![0];
            const saygId = withAddSaygResponse(match);
            await renderTournament(sideASideBTournament, permitted);

            await context.button(START_SCORING).click();

            reportedError.verifyNoError();
            expect(updatedTournament).not.toBeNull();
            expect(mockedUsedNavigate).toHaveBeenCalledWith(`/test#${saygId}`);
        });

        it('does not show live link in dialog if sideA won', async () => {
            const sayg = saygBuilder()
                .numberOfLegs(1)
                .yourName(sideA.name!)
                .opponentName(sideB.name)
                .scores(1, 0)
                .withLeg(0, (l) =>
                    l
                        .playerSequence('home', 'away')
                        .currentThrow('home')
                        .startingScore(501)
                        .home((c) =>
                            c.withThrow(180).withThrow(180).withThrow(141),
                        )
                        .away((c) => c.withThrow(100).withThrow(100)),
                )
                .addTo(saygDataLookup)
                .build();
            const tournamentData = buildTournament((m) =>
                m
                    .sideA(sideA, 3) // winner
                    .sideB(sideB, 0)
                    .saygId(sayg.id),
            );

            await renderTournament(
                tournamentData,
                permitted,
                {},
                `/test/#${sayg.id}`,
            );
            const createDataButton = context.required('button');
            expect(createDataButton.text()).toEqual('📊 3 - 0');

            await createDataButton.click();

            expect(dialog()).toBeTruthy();
            const heading = dialog().required('.modal-header').text();
            expect(heading).toContain('SIDE A vs SIDE B - best of 1');
            expect(dialog().html()).toContain('Match statistics');
        });

        it('does not show live link in dialog if sideB won', async () => {
            const sayg = saygBuilder()
                .numberOfLegs(1)
                .yourName(sideA.name!)
                .opponentName(sideB.name)
                .scores(0, 1)
                .withLeg(0, (l) =>
                    l
                        .playerSequence('home', 'away')
                        .currentThrow('home')
                        .startingScore(501)
                        .home((c) => c.withThrow(100).withThrow(100))
                        .away((c) =>
                            c.withThrow(180).withThrow(180).withThrow(141),
                        ),
                )
                .addTo(saygDataLookup)
                .build();
            const tournamentData = buildTournament((m) =>
                m
                    .sideA(sideA, 0)
                    .sideB(sideB, 3) // winner
                    .saygId(sayg.id),
            );
            await renderTournament(
                tournamentData,
                permitted,
                {},
                `/test/#${sayg.id}`,
            );
            const createDataButton = context.required('button');
            expect(createDataButton.text()).toEqual('📊 0 - 3');

            await createDataButton.click();

            expect(dialog()).toBeTruthy();
            const heading = dialog().required('.modal-header').text();
            expect(heading).toContain('SIDE A vs SIDE B - best of 1');
            expect(dialog().html()).toContain('Match statistics');
        });

        it('can close dialog', async () => {
            const saygId = createTemporaryId();
            const tournamentData = buildTournament((m) =>
                m.sideA(sideA).sideB(sideB).saygId(saygId),
            );

            await renderTournament(
                tournamentData,
                permitted,
                {},
                `/test/#${saygId}`,
            );

            await dialog().button('Close').click();

            expect(mockedUsedNavigate).toHaveBeenCalledWith('/test/');
        });

        it('can patch data with updated score', async () => {
            await executeSaygScoringTest(
                (m) => m.sideA(sideA).sideB(sideB).saygId(saygData.id),
                [177, 177, 100, 47],
            );

            expect(patchedData).toEqual([
                {
                    nestInRound: true,
                    patch: {
                        match: {
                            scoreA: 1,
                            scoreB: 0,
                            sideA: sideA.id,
                            sideB: sideB.id,
                        },
                    },
                    saygId: saygData.id,
                },
            ]);
        });

        it('reports and patches hi-checks when single-player', async () => {
            await executeSaygScoringTest(
                (m) => m.sideA(sideA).sideB(sideB).saygId(saygData.id),
                [100, 100, 100, 50, 151],
            );

            expect(getHiCheckPatches()).toEqual([
                {
                    patch: {
                        additionalOver100Checkout: {
                            score: 151,
                            name: sideA.players![0].name,
                            id: sideA.players![0].id,
                        },
                    },
                },
            ]);
        });

        it('reports and patches 180s when single-player', async () => {
            await executeSaygScoringTest(
                (m) => m.sideA(sideA).sideB(sideB).saygId(saygData.id),
                [180],
            );

            expect(patchedData).toEqual([
                {
                    patch: {
                        additional180: {
                            name: sideA.players![0].name,
                            id: sideA.players![0].id,
                        },
                    },
                },
            ]);
        });

        it('does not report or patch hi-checks when teams', async () => {
            const saygData = saygBuilder()
                .numberOfLegs(matchOptions.numberOfLegs!)
                .scores(0, 0)
                .yourName(teamA.name!)
                .opponentName(teamB.name)
                .startingScore(501)
                .addTo(saygDataLookup)
                .build();

            await executeSaygScoringTest(
                (m) => m.sideA(teamA).sideB(teamB).saygId(saygData.id),
                [100, 100, 100, 50, 151],
            );

            expect(getHiCheckPatches()).toEqual([]);
        });

        it('does not report or patch 180 when teams', async () => {
            const saygData = saygBuilder()
                .numberOfLegs(matchOptions.numberOfLegs!)
                .scores(0, 0)
                .yourName(teamA.name!)
                .opponentName(teamB.name)
                .startingScore(501)
                .addTo(saygDataLookup)
                .build();

            await executeSaygScoringTest(
                (m) => m.sideA(teamA).sideB(teamB).saygId(saygData.id),
                [180],
            );

            expect(patchedData).toEqual([]);
        });

        it('does not report or patch hi-checks when not single-player', async () => {
            const saygData = saygBuilder()
                .numberOfLegs(matchOptions.numberOfLegs!)
                .scores(0, 0)
                .yourName(pairA.name!)
                .opponentName(pairB.name)
                .startingScore(501)
                .addTo(saygDataLookup)
                .build();

            await executeSaygScoringTest(
                (m) => m.sideA(pairA).sideB(pairB).saygId(saygData.id),
                [100, 100, 100, 50, 151],
            );

            expect(getHiCheckPatches()).toEqual([]);
        });

        it('does not report or patch 180 when not single-player', async () => {
            const saygData = saygBuilder()
                .numberOfLegs(matchOptions.numberOfLegs!)
                .scores(0, 0)
                .yourName(pairA.name!)
                .opponentName(pairB.name)
                .startingScore(501)
                .addTo(saygDataLookup)
                .build();

            await executeSaygScoringTest(
                (m) => m.sideA(pairA).sideB(pairB).saygId(saygData.id),
                [180],
            );

            expect(patchedData).toEqual([]);
        });

        it('does not report or patch hi-checks when readonly', async () => {
            await executeSaygScoringTest(
                (m) => m.sideA(sideA).sideB(sideB).saygId(saygData.id),
                [100, 100, 100, 50, 151],
                true,
            );

            expect(getHiCheckPatches()).toEqual([]);
        });

        it('does not report or patch 180 when readonly', async () => {
            await executeSaygScoringTest(
                (m) => m.sideA(sideA).sideB(sideB).saygId(saygData.id),
                [180],
                true,
            );

            expect(patchedData).toEqual([]);
        });

        it('confirms before deleting sayg', async () => {
            const tournamentData = buildTournament((m) =>
                m.sideA(sideA).sideB(sideB).saygId(saygData.id),
            );

            await renderTournament(
                tournamentData,
                permittedWithDebug,
                {},
                `/test/#${saygData.id}`,
            );
            await context.button(START_SCORING).click();
            context.prompts.respondToConfirm(deleteSaygPrompt, false);

            await dialog().button('Debug options').click();
            const delSayg = dialog().required('.dropdown-item.text-danger');
            expect(delSayg.text()).toEqual('Delete sayg');
            await delSayg.click();

            reportedError.verifyNoError();
            context.prompts.confirmWasShown(deleteSaygPrompt);
        });

        it('can delete sayg then close dialog and update tournament data', async () => {
            const tournamentData = buildTournament((m) =>
                m.sideA(sideA).sideB(sideB).saygId(saygData.id),
            );
            const match = tournamentData.round?.matches![0]!;

            await renderTournament(
                tournamentData,
                permittedWithDebug,
                {},
                `/test/#${saygData.id}`,
            );
            await context.button(START_SCORING).click();
            context.prompts.respondToConfirm(deleteSaygPrompt, true);
            context.prompts.respondToConfirm(clearMatchScorePrompt, true);
            apiResponse = () => ({
                result: tournamentData,
                success: true,
            });

            await dialog().button('Debug options').click();
            const delSayg = dialog().required('.dropdown-item.text-danger');
            expect(delSayg.text()).toEqual('Delete sayg');
            await delSayg.click();

            reportedError.verifyNoError();
            expect(deletedSayg).toEqual({
                id: tournamentData.id,
                matchId: match.id,
            });
            expect(updatedTournament).toEqual(tournamentData);
            expect(mockedUsedNavigate).toHaveBeenCalledWith('/test/');
        });

        it('shows error if unable to delete sayg', async () => {
            const matchId = createTemporaryId();
            const tournamentData = buildTournament(
                (m) => m.sideA(sideA).sideB(sideB).saygId(saygData.id),
                matchId,
            );

            await renderTournament(
                tournamentData,
                permittedWithDebug,
                {},
                `/test/#${saygData.id}`,
            );
            await context.button(START_SCORING).click();
            context.prompts.respondToConfirm(deleteSaygPrompt, true);
            context.prompts.respondToConfirm(clearMatchScorePrompt, false);
            apiResponse = () => ({
                success: false,
                errors: ['SOME ERROR'],
            });

            await dialog().button('Debug options').click();
            const delSayg = dialog().required('.dropdown-item.text-danger');
            expect(delSayg.text()).toEqual('Delete sayg');
            await delSayg.click();

            reportedError.verifyErrorEquals(apiResponse?.());
            expect(deletedSayg).toEqual({
                id: tournamentData.id,
                matchId: matchId,
            });
            expect(updatedTournament).toBeNull();
            expect(dialog()).toBeTruthy();
        });
    });
});
