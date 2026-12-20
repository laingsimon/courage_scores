import { defineConfig } from 'vitest/config';

export default defineConfig({
    test: {
        environment: 'jsdom',
        include: ['src/**/*.test.{ts,tsx}'],
        globals: true,
        setupFiles: ['./setup.vitest.js'],
        maxWorkers: '50%',
        reporters: ['default', 'junit'],
        outputFile: { junit: './junit.xml' },
        coverage: {
            provider: 'v8',
            reporter: ['lcov'],
            exclude: [
                'src/index.tsx',
                'src/tests/**/*.ts',
                'coverage/**/*.js',
                'dist/**/*.*',
                'src/interfaces/apis/**/*.ts',
                'src/interfaces/models/**/*.ts',
            ],
        },
    },
});
