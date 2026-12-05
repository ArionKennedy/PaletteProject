import { useState } from 'react';
import { ActivityIndicator, StyleSheet, Text, View } from 'react-native';

import { ActionButton } from '@/components/action-button';
import { LibraryAction } from '@/components/library-action';
import { ShareButton } from '@/components/ui/share-button';
import { useTheme } from '@/hooks/use-theme';
import { MediaActionHeight, Spacing } from '@/lib/theme';
import type { LibraryMediaType } from '@/types/library';

type MediaActionsProps = {
  type: LibraryMediaType;
  externalId: string;
  initialSaved?: boolean;
  showRateButton: boolean;
  loading: boolean;
  onOpenEditor: () => void;
  onShare: () => void;
};

export function MediaActions({
  type,
  externalId,
  initialSaved,
  showRateButton,
  loading,
  onOpenEditor,
  onShare,
}: MediaActionsProps) {
  const theme = useTheme();
  const [librarySaved, setLibrarySaved] = useState(initialSaved);
  const [libraryError, setLibraryError] = useState<string | null>(null);

  return (
    <View style={styles.container}>
      <View style={styles.actionsRow}>
        <LibraryAction
          type={type}
          externalId={externalId}
          initialSaved={initialSaved}
          onError={setLibraryError}
          onSavedChange={setLibrarySaved}
        />
        {showRateButton && librarySaved && (
          <ActionButton
            label="Add Review"
            variant="outline"
            height={MediaActionHeight}
            backgroundColor={theme.control}
            hoverBackgroundColor={theme.controlHover}
            onPress={onOpenEditor}
            disabled={loading}
          />
        )}
        {loading && <ActivityIndicator size="small" color={theme.textSecondary} />}
        {librarySaved && <ShareButton onShare={async () => onShare()} />}
      </View>

      {libraryError && (
        <Text accessibilityRole="alert" style={{ color: theme.textSecondary }}>{libraryError}</Text>
      )}
    </View>
  );
}

const styles = StyleSheet.create({
  container: {
    alignSelf: 'stretch',
    gap: Spacing.two,
  },
  actionsRow: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'center',
    flexWrap: 'wrap',
    gap: Spacing.two,
  },
});
