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
import { ConfiguredFeatureDto } from '../../interfaces/models/dtos/ConfiguredFeatureDto.ts';
import { IFeatureApi } from '../../interfaces/apis/IFeatureApi.ts';
import { FeatureAdmin } from './FeatureAdmin.tsx';
import { createTemporaryId } from '../../helpers/projection.ts';

describe('FeatureAdmin', () => {
    let context: TestContext;
    let reportedError: ErrorState;
    let features: ConfiguredFeatureDto[] | null;
    const featureApi = api<IFeatureApi>({
        async getFeatures(): Promise<ConfiguredFeatureDto[]> {
            return features!;
        },
    });

    afterEach(async () => {
        await cleanUp(context);
    });

    beforeEach(() => {
        reportedError = new ErrorState();
        features = null;
    });

    async function renderComponent() {
        context = await renderApp(
            iocProps({ featureApi }),
            brandingProps(),
            appProps(
                {
                    account: user(),
                },
                reportedError,
            ),
            <AdminContainer tables={[]} accounts={[]} reloadAccounts={noop}>
                <FeatureAdmin />
            </AdminContainer>,
        );
    }

    describe('renders', () => {
        it('a list of features', async () => {
            features = [
                {
                    name: 'FEATURE 1',
                    description: 'FEATURE 1 DESC',
                    id: createTemporaryId(),
                    valueType: 'String',
                },
            ];

            await renderComponent();

            expect(context.text()).toContain('FEATURE 1');
        });
    });
});
