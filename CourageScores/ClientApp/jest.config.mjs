export default {
    testEnvironment: 'jest-environment-jsdom',
    testMatch: ['**/*.test.ts', '**/*.test.tsx'],
    maxWorkers: '50%',
    coverageReporters: ['lcov'],
    transform: {
        '^.+\\.[jt]sx?$': [
            '@swc/jest',
            {
                jsc: {
                    parser: { syntax: 'typescript', tsx: true },
                    transform: { react: { runtime: 'automatic' } },
                    target: 'es2022',
                },
                module: { type: 'commonjs' },
            },
        ],
    },
    moduleNameMapper: {
        '\\.(css|less)$': '<rootDir>/src/__mocks__/style-mock.js',
        '^.+\\.(jpg|jpeg|png|gif|webp|avif|svg)$':
            '<rootDir>/src/__mocks__/file-mock.js',
    },
    collectCoverageFrom: [
        '!src/index.tsx',
        '!src/tests/**/*.ts',
        '!coverage/**/*.js',
        '!dist/**/*.*',
        '!src/interfaces/apis/**/*.ts',
        '!src/interfaces/models/**/*.ts',
    ],
    setupFiles: ['<rootDir>/setup.jest.js'],
};
