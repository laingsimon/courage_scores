import { TeamPlayerDto } from '../../interfaces/models/dtos/Team/TeamPlayerDto';
import { sideBuilder } from '../../helpers/builders/tournaments.ts';
import { IComponent } from '../../helpers/tests.tsx';

export interface ISideInfo {
    sideAwinner?: boolean;
    sideBwinner?: boolean;
    sideAname?: string;
    sideAmnemonic?: string;
    sideBname?: string;
    sideBmnemonic?: string;
    scoreA?: string;
    scoreB?: string;
    saygLink?: string;
}

export function createSide(n: string, p?: TeamPlayerDto) {
    return (builder) => {
        const side = builder.name(n);
        return p ? side.withPlayer(p) : side;
    };
}

export function side(name: string, player: TeamPlayerDto) {
    return createSide(name, player)(sideBuilder()).build();
}

export function whoIsPlayingText(li: IComponent): string {
    return li.hasClass('text-decoration-line-through')
        ? '-' + li.text() + '-'
        : li.text();
}

export function linkHref(container: IComponent): string | null {
    return container.optional('a')?.element<HTMLAnchorElement>().href ?? null;
}

export function match(
    sideA: string,
    scoreA: string,
    sideB: string,
    scoreB: string,
    winner?: string,
    saygLink?: string,
): ISideInfo {
    return {
        sideAname: sideA,
        sideBname: sideB,
        sideAwinner: winner === 'a' || undefined,
        sideBwinner: winner === 'b' || undefined,
        scoreA: scoreA,
        scoreB: scoreB,
        saygLink,
    };
}
