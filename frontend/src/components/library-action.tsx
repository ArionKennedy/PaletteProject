import { useCallback, useRef, useState } from 'react';
import { useFocusEffect } from 'expo-router';
import { LIBRARY_MESSAGES } from '@/constants/logging';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { useTheme } from '@/hooks/use-theme';
import { MediaActionHeight } from '@/lib/theme';
import { getLibrarySavedStatus, setLibrarySavedStatus } from '@/services/library';
import type { LibraryMediaType } from '@/types/library';
import {
  getMediaConsumptionLabel,
  getMediaNonConsumptionLabel,
} from '@/types/mediaLookupResult';

type LibraryActionProps = {
  type: LibraryMediaType;
  externalId: string;
  initialSaved?: boolean;
  onError: (message: string | null) => void;
  onSavedChange?: (saved: boolean) => void;
};

export function LibraryAction({
  type,
  externalId,
  initialSaved,
  onError,
  onSavedChange,
}: LibraryActionProps) {
  const theme = useTheme();
  const [saved, setSaved] = useState(initialSaved);
  const [saving, setSaving] = useState(false);
  const [hovered, setHovered] = useState(false);
  const didFocus = useRef(false);
  const mutationVersion = useRef(0);
  const pending = useRef(false);

  const consumedOption = { value: 'saved', label: getMediaConsumptionLabel(type) };
  const notConsumedOption = { value: 'not-saved', label: getMediaNonConsumptionLabel(type) };
  const selectedOption = saved ? consumedOption : notConsumedOption;

  useFocusEffect(useCallback(() => {
    if (!didFocus.current && initialSaved !== undefined) {
      didFocus.current = true;
      return;
    }

    // Keep the existing selection visible if a retained screen regains focus.
    didFocus.current = true;
    let active = true;
    const version = mutationVersion.current;
    const canApply = () => active && !pending.current && version === mutationVersion.current;
    if (!pending.current) {
      void getLibrarySavedStatus(type, externalId)
        .then(result => {
          if (canApply()) {
            setSaved(result.saved);
            onSavedChange?.(result.saved);
            onError(null);
          }
        })
        .catch((problem: unknown) => {
          if (canApply() && initialSaved === undefined) {
            onError(problem instanceof Error ? problem.message : LIBRARY_MESSAGES.savedStatusCheckFailed);
          }
        });
    }
    return () => { active = false; };
  }, [externalId, initialSaved, onError, onSavedChange, type]));

  async function updateSaved(nextSaved: boolean) {
    if (saved === undefined || pending.current || nextSaved === saved) return;
    pending.current = true;
    mutationVersion.current += 1;
    setSaving(true);
    setSaved(nextSaved);
    onSavedChange?.(nextSaved);
    onError(null);
    try {
      const result = await setLibrarySavedStatus(type, externalId, nextSaved);
      setSaved(result.saved);
      onSavedChange?.(result.saved);
    } catch (problem) {
      setSaved(saved);
      onSavedChange?.(saved);
      onError(problem instanceof Error ? problem.message : LIBRARY_MESSAGES.updateFailed);
    } finally {
      pending.current = false;
      setSaving(false);
    }
  }

  if (saved === undefined) return null;

  return (
    <Select
      value={selectedOption}
      onValueChange={option => {
        if (option) void updateSaved(option.value === 'saved');
      }}
      disabled={saving}>
      <SelectTrigger
        className="py-0 focus:ring-0 focus-visible:ring-0 focus-visible:ring-offset-0"
        onHoverIn={() => setHovered(true)}
        onHoverOut={() => setHovered(false)}
        style={{
          height: MediaActionHeight,
          borderWidth: 1,
          borderColor: theme.border,
          backgroundColor: hovered ? theme.controlHover : theme.control,
        }}>
        <SelectValue style={{ color: theme.text }} placeholder={consumedOption.label} />
      </SelectTrigger>
      <SelectContent style={{ backgroundColor: theme.control, borderColor: theme.border }}>
        <LibrarySelectItem value={consumedOption.value} label={consumedOption.label} />
        <LibrarySelectItem value={notConsumedOption.value} label={notConsumedOption.label} />
      </SelectContent>
    </Select>
  );
}

function LibrarySelectItem({ value, label }: { value: string; label: string }) {
  const theme = useTheme();

  return (
    <SelectItem
      value={value}
      label={label}
      className="data-[highlighted]:bg-[#2E3135] hover:bg-[#2E3135] focus:bg-[#2E3135] active:bg-[#2E3135]"
      textStyle={{ color: theme.text }}
    />
  );
}
