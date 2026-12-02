import { useCallback, useEffect, useRef, useState } from 'react';
import { View, Text, StyleSheet, Platform } from 'react-native';
import { Stack } from 'expo-router';
import { useUser } from '@clerk/expo';
import { Film, Tv, BookOpen, Gamepad2, type LucideIcon } from 'lucide-react-native';
import { useTheme } from '@/hooks/use-theme';
import { Spacing } from '@/lib/theme';
import { Avatar, AvatarFallback, AvatarImage } from '@/components/ui/avatar';
import { ShareButton } from '@/components/ui/share-button';
import { ShareModal } from '@/components/ui/share-modal';
import ShareableStats, { type ShareableStatsRef } from '@/components/ui/shareable-stats';
import { getLibraryCounts } from '@/services/library';
import type { LibraryCounts } from '@/types/library';

export default function ProfilePage() {
  const { user } = useUser();
  const theme = useTheme();
  const [counts, setCounts] = useState<LibraryCounts | null>(null);
  const [sharing, setSharing] = useState(false);
  const shareableRef = useRef<ShareableStatsRef>(null);

  const loadCounts = useCallback(async () => {
    try {
      const result = await getLibraryCounts();
      setCounts(result);
    } catch {
      // counts stay null, cards hidden
    }
  }, []);

  useEffect(() => { void loadCounts(); }, [loadCounts]);

  const movieHours = counts?.movieMinutes != null
    ? Math.floor(counts.movieMinutes / 60)
    : null;

  const handleShare = async () => {
    setSharing(true);
  };

  return (
    <>
      <Stack.Screen options={{ title: user?.username ?? 'Profile' }} />
      <View style={[styles.container, { backgroundColor: theme.background }, Platform.OS === 'web' && { marginTop: 80 }]}>

        <View style={styles.header}>
          <Avatar alt={`${user?.username}'s avatar`} className="size-16">
            {user?.imageUrl ? <AvatarImage source={{ uri: user.imageUrl }} /> : null}
            <AvatarFallback>
              <Text style={{ color: theme.text, fontSize: 20, fontWeight: '600' }}>
                {user?.username?.charAt(0)?.toUpperCase()}
              </Text>
            </AvatarFallback>
          </Avatar>
          <View>
            <Text style={[styles.username, { color: theme.text }]}>{user?.username}</Text>
            {user?.createdAt && (
              <Text style={[styles.since, { color: theme.textSecondary }]}>
                since {user.createdAt.toLocaleDateString('en-GB')}
              </Text>
            )}
          </View>
        </View>

        {counts && (
          <View style={styles.cards}>
            <StatCard icon={Film} label="Movies" count={counts.movie} sub={movieHours !== null ? `${movieHours}h watched` : undefined} theme={theme} />
            <StatCard icon={Tv} label="TV Shows" count={counts.tv} theme={theme} />
            <StatCard icon={BookOpen} label="Books" count={counts.book} theme={theme} />
            <StatCard icon={Gamepad2} label="Games" count={counts.game ?? 0} theme={theme} />
          </View>
        )}

        {counts && (
          <View style={styles.shareRow}>
            <ShareButton onShare={handleShare} />
          </View>
        )}

      </View>

      {counts && user?.username && (
        <ShareModal
          visible={sharing}
          shareableRef={shareableRef}
          onDismiss={() => setSharing(false)}
        >
          <ShareableStats
            ref={shareableRef}
            username={user.username}
            counts={counts}
            movieHours={movieHours}
          />
        </ShareModal>
      )}
    </>
  );
}

type StatCardProps = {
  icon: LucideIcon;
  label: string;
  count: number;
  sub?: string;
  theme: ReturnType<typeof import('@/hooks/use-theme').useTheme>;
};

function StatCard({ icon: Icon, label, count, sub, theme }: StatCardProps) {
  return (
    <View style={[styles.card, { backgroundColor: theme.backgroundElement }]}>
      <Icon size={24} color={theme.textSecondary} />
      <View style={styles.cardBody}>
        <Text style={[styles.cardLabel, { color: theme.textSecondary }]}>{label}</Text>
        {sub && <Text style={[styles.cardSub, { color: theme.textSecondary }]}>{sub}</Text>}
      </View>
      <Text style={[styles.cardCount, { color: theme.text }]}>{count}</Text>
    </View>
  );
}

const styles = StyleSheet.create({
  container: {
    flex: 1,
    padding: Spacing.four,
    gap: Spacing.four,
  },
  header: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: Spacing.three,
  },
  username: {
    fontSize: 24,
    fontWeight: '700',
  },
  since: {
    fontSize: 14,
    marginTop: 2,
  },
  cards: {
    gap: Spacing.two,
  },
  shareRow: {
    alignItems: 'center',
  },
  card: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: Spacing.three,
    borderRadius: 12,
    padding: Spacing.three,
  },
  cardBody: {
    flex: 1,
    gap: 2,
  },
  cardLabel: {
    fontSize: 15,
    fontWeight: '600',
  },
  cardSub: {
    fontSize: 12,
  },
  cardCount: {
    fontSize: 24,
    fontWeight: '700',
  },
});
