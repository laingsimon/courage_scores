import { AdminHome } from './AdminHome.tsx';
import { AdminContainer } from './AdminContainer.tsx';
import {
    api,
    appProps,
    brandingProps,
    cleanUp,
    ErrorState,
    iocProps,
    noop,
    renderApp,
    TestContext,
    user,
} from '../../helpers/tests.tsx';
import { TableDto } from '../../interfaces/models/dtos/Data/TableDto.ts';
import { UserDto } from '../../interfaces/models/dtos/Identity/UserDto.ts';
import { TemplateDto } from '../../interfaces/models/dtos/Season/Creation/TemplateDto.ts';
import { WebSocketDto } from '../../interfaces/models/dtos/Live/WebSocketDto.ts';
import { IClientActionResultDto } from '../common/IClientActionResultDto.ts';
import { AccountApi } from '../../interfaces/apis/IAccountApi.ts';
import { SeasonTemplateApi } from '../../interfaces/apis/ISeasonTemplateApi.ts';
import { ILiveApi } from '../../interfaces/apis/ILiveApi.ts';
import { DataApi } from '../../interfaces/apis/IDataApi.ts';
import { IFeatureApi } from '../../interfaces/apis/IFeatureApi.ts';
import { ConfiguredFeatureDto } from '../../interfaces/models/dtos/ConfiguredFeatureDto.ts';
import { AccessOption } from '../../interfaces/models/dtos/Identity/AccessOption.ts';

describe('AdminHome', () => {
    let context: TestContext;
    let reportedError: ErrorState;
    const dataApi = api<DataApi>({
        tables: async (): Promise<TableDto[]> => {
            return [];
        },
    });
    const accountApi = api<AccountApi>({
        getAll: async (): Promise<UserDto[]> => {
            return [];
        },
    });
    const templateApi = api<SeasonTemplateApi>({
        getAll: async (): Promise<TemplateDto[]> => {
            return [];
        },
    });
    const liveApi = api<ILiveApi>({
        getAll: async (): Promise<IClientActionResultDto<WebSocketDto[]>> => {
            return {
                success: true,
                result: [],
            };
        },
    });
    const featureApi = api<IFeatureApi>({
        async getFeatures(): Promise<ConfiguredFeatureDto[]> {
            return [];
        },
    });

    afterEach(async () => {
        await cleanUp(context);
    });

    beforeEach(() => {
        reportedError = new ErrorState();
    });

    async function assertTab(
        access: AccessOption[],
        href: string,
        exists: boolean,
    ) {
        context = await renderApp(
            iocProps({ dataApi, accountApi, templateApi, liveApi, featureApi }),
            brandingProps(),
            appProps({ account: user(access) }, reportedError),
            <AdminContainer tables={[]} accounts={[]} reloadAccounts={noop}>
                <AdminHome />
            </AdminContainer>,
            '/admin/:mode',
            href,
        );

        const tab = context.optional(`.nav-tabs .nav-item a[href="${href}"]`);

        reportedError.verifyNoError();
        if (exists) {
            expect(tab).not.toBeUndefined();
        } else {
            expect(tab).toBeUndefined();
        }
    }

    async function assertContent(
        access: AccessOption[],
        address: string,
        expectContent: string,
    ) {
        context = await renderApp(
            iocProps({ dataApi, accountApi, templateApi, liveApi, featureApi }),
            brandingProps(),
            appProps(
                {
                    appLoading: false,
                    account: user(access),
                },
                reportedError,
            ),
            <AdminContainer tables={[]} accounts={[]} reloadAccounts={noop}>
                <AdminHome />
            </AdminContainer>,
            '/admin/:mode',
            address,
        );

        reportedError.verifyNoError();
        const content = context.required(`div.content-background`);
        expect(content.html()).toContain(expectContent);
    }

    describe('user admin', () => {
        it('shows user admin if permitted', async () => {
            await assertTab([AccessOption.manageAccess], '/admin/user', true);
        });

        it('excludes user admin if not permitted', async () => {
            await assertTab([], '/admin/user', false);
        });

        it('renders the user admin content', async () => {
            await assertContent(
                [AccessOption.manageAccess],
                '/admin/user',
                'Manage access',
            );
        });
    });

    describe('import', () => {
        it('shows import if permitted', async () => {
            await assertTab([AccessOption.importData], '/admin/import', true);
        });

        it('excludes import if not permitted', async () => {
            await assertTab([], '/admin/import', false);
        });

        it('renders the import data content', async () => {
            await assertContent(
                [AccessOption.importData],
                '/admin/import',
                'Import data',
            );
        });
    });

    describe('export', () => {
        it('shows export if permitted', async () => {
            await assertTab([AccessOption.exportData], '/admin/export', true);
        });

        it('excludes export if not permitted', async () => {
            await assertTab([], '/admin/export', false);
        });

        it('renders the export data content', async () => {
            await assertContent(
                [AccessOption.exportData],
                '/admin/export',
                'Export data',
            );
        });
    });

    describe('errors', () => {
        it('shows view errors if permitted', async () => {
            await assertTab(
                [AccessOption.viewExceptions],
                '/admin/errors',
                true,
            );
        });

        it('excludes view errors if not permitted', async () => {
            await assertTab([], '/admin/errors', false);
        });

        it('renders the errors content', async () => {
            await assertContent(
                [AccessOption.viewExceptions],
                '/admin/errors',
                'View recent errors',
            );
        });
    });

    describe('template admin', () => {
        it('shows template admin if permitted', async () => {
            await assertTab(
                [AccessOption.manageSeasonTemplates],
                '/admin/templates',
                true,
            );
        });

        it('excludes template admin if not permitted', async () => {
            await assertTab([], '/admin/templates', false);
        });

        it('renders the templates content', async () => {
            await assertContent(
                [AccessOption.manageSeasonTemplates],
                '/admin/templates',
                'Manage templates',
            );
        });
    });

    describe('socket admin', () => {
        it('shows socket admin if permitted', async () => {
            await assertTab(
                [AccessOption.manageSockets],
                '/admin/sockets',
                true,
            );
        });

        it('excludes socket admin if not permitted', async () => {
            await assertTab([], '/admin/sockets', false);
        });

        it('renders the socket admin content', async () => {
            await assertContent(
                [AccessOption.manageSockets],
                '/admin/sockets',
                'Manage sockets',
            );
        });
    });

    describe('data browser', () => {
        it('shows browser if permitted', async () => {
            await assertTab([AccessOption.exportData], '/admin/browser', true);
        });

        it('excludes browser if not permitted', async () => {
            await assertTab([], '/admin/browser', false);
        });

        it('renders the browser data content', async () => {
            await assertContent(
                [AccessOption.exportData],
                '/admin/browser',
                'Data Browser',
            );
        });
    });

    describe('features', () => {
        it('shows features if permitted', async () => {
            await assertTab(
                [AccessOption.manageFeatures],
                '/admin/features',
                true,
            );
        });

        it('excludes features if not permitted', async () => {
            await assertTab([], '/admin/features', false);
        });

        it('renders the features data content', async () => {
            await assertContent(
                [AccessOption.manageFeatures],
                '/admin/features',
                'Manage features',
            );
        });
    });

    it('shows loading when appLoading', async () => {
        context = await renderApp(
            iocProps({ dataApi, accountApi, templateApi, liveApi }),
            brandingProps(),
            appProps({ appLoading: true }),
            <AdminContainer tables={[]} accounts={[]} reloadAccounts={noop}>
                <AdminHome />
            </AdminContainer>,
        );

        const loading = context.optional('.loading-background');
        expect(loading).not.toBeNull();
    });

    it('shows not permitted when finished loading', async () => {
        context = await renderApp(
            iocProps({ dataApi, accountApi, templateApi, liveApi }),
            brandingProps(),
            appProps({ appLoading: false }),
            <AdminContainer tables={[]} accounts={[]} reloadAccounts={noop}>
                <AdminHome />
            </AdminContainer>,
        );

        const tabs = context.all('.nav-tabs .nav-item');
        expect(tabs.length).toEqual(0);
        expect(context.html()).toContain(
            "You're not permitted to use this function",
        );
    });
});
