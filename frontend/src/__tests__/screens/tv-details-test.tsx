
import React from 'react';
import {
    render,
    screen,
    waitFor,
} from '@testing-library/react-native';

import { tvLookup } from '@/services/lookup';
import TvDetailsPage from '@/app/(app)/(tabs)/search/[type]/[id]';
import type { TvLookupResult } from '@/types/tvLookupResult';

// Mocks

jest.mock('@/services/lookup', () => ({
    tvLookup: jest.fn(),
}));

// Provide the media type and ID required by the unified detail route
jest.mock('expo-router', () => ({
    useLocalSearchParams: jest.fn(() => ({
        type: 'tv',
        id: '1396',
    })),
    Stack: {
        Screen: () => null,
    },
    useFocusEffect: jest.fn(),
}));

// LibraryAction brings in the Clerk/API dependency chain — not under test here
jest.mock('@/components/library-action', () => ({
    LibraryAction: () => null,
}));

// Reviews also import the Clerk/API chain — keep these suites isolated.
jest.mock('@/services/reviews', () => ({
  getReview: jest.fn().mockResolvedValue(null),
  saveReview: jest.fn(),
  deleteReview: jest.fn(),
}));

jest.mock('@/hooks/use-theme', () => ({
    useTheme: () => ({
        background: '#000000',
        text: '#ffffff',
        textSecondary: '#888888',
        backgroundElement: '#111111',
    }),
}));

// Fixtures

const mockTv: TvLookupResult = {
    externalId: '1396',
    mediaType: 'tv',
    title: 'Breaking Bad',
    releaseDate: '2008-01-20',
    posterUrl: null,
    description: 'A high school chemistry teacher turned drug kingpin.',
    numberOfSeasons: 5,
};

// Tests

describe('<TvDetailsPage />', () => {
    test('does not show content before the TV show data arrives', async () => {
        (tvLookup as jest.Mock).mockImplementation(
            () => new Promise(() => {})
        );

        await render(<TvDetailsPage />);

        expect(screen.queryByText('Breaking Bad')).toBeNull();
    });

    test('renders the TV show title, first air year, season count and description after the data loads', async () => {
        (tvLookup as jest.Mock).mockResolvedValue(mockTv);

        await render(<TvDetailsPage />);

        await waitFor(() => {
            expect(
                screen.getByText('First Air: 2008 · 5 Seasons')
            ).toBeTruthy();

            expect(
                screen.getByText('Breaking Bad')
            ).toBeTruthy();

            expect(
                screen.getByText(
                    'A high school chemistry teacher turned drug kingpin.'
                )
            ).toBeTruthy();
        });
    });

    test('uses singular "Season" when numberOfSeasons is 1', async () => {
        (tvLookup as jest.Mock).mockResolvedValue({
            ...mockTv,
            numberOfSeasons: 1,
        });

        await render(<TvDetailsPage />);

        await waitFor(() => {
            expect(
                screen.getByText('First Air: 2008 · 1 Season')
            ).toBeTruthy();
        });
    });

    test('shows an error message when the lookup fails', async () => {
        (tvLookup as jest.Mock).mockRejectedValue(
            new Error('TV show not found')
        );

        await render(<TvDetailsPage />);

        await waitFor(() => {
            expect(
                screen.getByText('TV show not found')
            ).toBeTruthy();
        });
    });

    test('shows "No poster" placeholder when posterUrl is null', async () => {
        (tvLookup as jest.Mock).mockResolvedValue({
            ...mockTv,
            posterUrl: null,
        });

        await render(<TvDetailsPage />);

        await waitFor(() => {
            expect(screen.getByText('No poster')).toBeTruthy();
        });
    });
});