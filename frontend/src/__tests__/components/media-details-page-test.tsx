import React from 'react';
import { render, screen } from '@testing-library/react-native';
import MediaDetailsPage from '@/components/media-details-page';
import { ShareButton } from '@/components/ui/share-button';
import type { MediaDetail } from '@/types/mediaDetail';

import React from 'react';
import {
    render,
    screen,
    waitFor,
} from '@testing-library/react-native';

import { movieLookup } from '@/services/lookup';
import MovieDetailsPage from '@/app/(app)/(tabs)/search/[type]/[id]';
import type { MovieLookupResult } from '@/types/movieLookupResult';

// Mocks

jest.mock('@/services/lookup', () => ({
    movieLookup: jest.fn(),
}));

// Provide the media type and ID required by the unified detail route
jest.mock('expo-router', () => ({
    useLocalSearchParams: jest.fn(() => ({
        type: 'movie',
        id: '27205',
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

jest.mock('@/components/ui/share-button', () => ({
  ShareButton: jest.fn(() => null),
}));

jest.mock('@/components/ui/share-modal', () => ({
  ShareModal: () => null,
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

const mockMovie: MovieLookupResult = {
    externalId: '27205',
    mediaType: 'movie',
    title: 'Inception',
    releaseDate: '2010-07-16',
    posterUrl: null,
    description: 'A thief who steals corporate secrets.',
    runtime: 148,
};

// Tests

describe('<MovieDetailsPage />', () => {
    test('does not show content before the movie data arrives', async () => {
        (movieLookup as jest.Mock).mockImplementation(
            () => new Promise(() => {})
        );

        await render(<MovieDetailsPage />);

        expect(screen.queryByText('Inception')).toBeNull();
    });

    test('renders the movie title, release year, runtime and description after the data loads', async () => {
        (movieLookup as jest.Mock).mockResolvedValue(mockMovie);

        await render(<MovieDetailsPage />);

        await waitFor(() => {
            expect(screen.getByText('Inception')).toBeTruthy();

            expect(
                screen.getByText(
                    'A thief who steals corporate secrets.'
                )
            ).toBeTruthy();

            expect(
                screen.getByText('2010 · 2h 28m')
            ).toBeTruthy();
        });
    });

    test('shows an error message when the lookup fails', async () => {
        (movieLookup as jest.Mock).mockRejectedValue(
            new Error('Movie not found')
        );

        await render(<MovieDetailsPage />);

        await waitFor(() => {
            expect(
                screen.getByText('Movie not found')
            ).toBeTruthy();
        });
    });

    test('shows "No poster" placeholder when posterUrl is null', async () => {
        (movieLookup as jest.Mock).mockResolvedValue({
            ...mockMovie,
            posterUrl: null,
        });

        await render(<MovieDetailsPage />);


  test('shows "No description available." when description is null', async () => {
    await render(
      <MediaDetailsPage
        media={{ ...mockMedia, description: null }}
        error={null}
        metaText=""
        errorTitle="Movie"
        type="movie"
      />
    );

    expect(screen.getByText('No description available.')).toBeTruthy();
  });



  test('shows the share button when the item is saved', async () => {
    jest.mocked(ShareButton).mockClear();
    await render(
      <MediaDetailsPage media={mockMedia} error={null} metaText="" errorTitle="Movie" type="movie" shareable={true} />
    );

    expect(ShareButton).toHaveBeenCalled();
  });



  test('hides the share button when the item is not saved', async () => {
    jest.mocked(ShareButton).mockClear();
    await render(
      <MediaDetailsPage media={mockMedia} error={null} metaText="" errorTitle="Movie" type="movie" shareable={false} />
    );

    expect(ShareButton).not.toHaveBeenCalled();
  });

  

  test('shows a "No poster" placeholder when posterUrl is null', async () => {
    await render(
      <MediaDetailsPage
        media={{ ...mockMedia, posterUrl: null }}
        error={null}
        metaText=""
        errorTitle="Movie"
        type="movie"
      />
    );

    await waitFor(() => {
      expect(screen.getByText('No poster')).toBeTruthy();
    });
  });
});
});
