import React, { useRef, forwardRef, useImperativeHandle } from 'react';
import { View, StyleSheet, Text, Share } from 'react-native';
import { captureRef } from 'react-native-view-shot';
import { useTheme } from '@/hooks/use-theme';
import { Spacing } from '@/lib/theme';
import type { LibraryCounts } from '@/types/library';

export type ShareableStatsRef = {
  share: () => Promise<void>;
};

type ShareableStatsProps = {
  username: string;
  counts: LibraryCounts;
  movieHours: number | null;
};

const ShareableStats = forwardRef<ShareableStatsRef, ShareableStatsProps>(
  ({ username, counts, movieHours }, ref) => {
    const viewRef = useRef<View>(null);
    const theme = useTheme();

    useImperativeHandle(ref, () => ({
      share: async () => {
        try {
          const uri = await captureRef(viewRef, { format: 'png', quality: 0.9 });
          await Share.share({ url: uri, title: `${username}'s Palette stats` });
        } catch (err) {
          console.error(err);
        }
      },
    }));

    const stats = [
      { label: 'Movies', value: counts.movie, sub: movieHours !== null ? `${movieHours}h watched` : null },
      { label: 'TV Shows', value: counts.tv, sub: null },
      { label: 'Books', value: counts.book, sub: null },
      { label: 'Games', value: counts.game ?? 0, sub: null },
    ];

    return (
      <View ref={viewRef} collapsable={false} style={[styles.card, { backgroundColor: theme.background }]}>
        <Text style={[styles.username, { color: theme.text }]}>{username}</Text>
        <Text style={[styles.subtitle, { color: theme.textSecondary }]}>My Palette Stats</Text>
        <View style={styles.stats}>
          {stats.map(stat => (
            <View key={stat.label} style={[styles.statRow, { borderBottomColor: theme.backgroundElement }]}>
              <Text style={[styles.statLabel, { color: theme.textSecondary }]}>{stat.label}</Text>
              <View style={styles.statRight}>
                <Text style={[styles.statValue, { color: theme.text }]}>{stat.value}</Text>
                {stat.sub && <Text style={[styles.statSub, { color: theme.textSecondary }]}>{stat.sub}</Text>}
              </View>
            </View>
          ))}
        </View>
      </View>
    );
  }
);

export default ShareableStats;

const styles = StyleSheet.create({
  card: {
    padding: 24,
    width: 320,
    borderRadius: 16,
  },
  username: {
    fontSize: 22,
    fontWeight: '700',
  },
  subtitle: {
    fontSize: 13,
    marginTop: 2,
    marginBottom: Spacing.three,
  },
  stats: {
    gap: 0,
  },
  statRow: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'center',
    paddingVertical: Spacing.two,
    borderBottomWidth: 1,
  },
  statLabel: {
    fontSize: 15,
    fontWeight: '500',
  },
  statRight: {
    alignItems: 'flex-end',
  },
  statValue: {
    fontSize: 18,
    fontWeight: '700',
  },
  statSub: {
    fontSize: 11,
    marginTop: 1,
  },
});
