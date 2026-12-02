
import {
    Pressable,
    StyleSheet,
    Text,
    View,
} from 'react-native';

import { useTheme } from '@/hooks/use-theme';

export type MediaCategoryTab<T extends string> = {
    value: T;
    label: string;
};

type MediaCategoryTabsProps<T extends string> = {
    tabs: readonly MediaCategoryTab<T>[];
    selected: T;
    onSelect: (value: T) => void;
};

export default function MediaCategoryTabs<T extends string>({
    tabs,
    selected,
    onSelect,
}: MediaCategoryTabsProps<T>) {
    const theme = useTheme();

    return (
        <View
            accessibilityRole="tablist"
            style={styles.container}
        >
            {tabs.map(tab => {
                const isSelected = selected === tab.value;

                return (
                    <View
                        key={tab.value}
                        style={[
                            styles.tabContainer,
                            { width: `${100 / tabs.length}%` },
                        ]}
                    >
                        <Pressable
                            accessibilityRole="tab"
                            accessibilityState={{
                                selected: isSelected,
                            }}
                            onPress={() => onSelect(tab.value)}
                            style={styles.tab}
                        >
                            <Text
                                numberOfLines={1}
                                style={[
                                    styles.label,
                                    {
                                        color: isSelected
                                            ? theme.text
                                            : theme.textSecondary,
                                        fontWeight: isSelected
                                            ? '700'
                                            : '500',
                                    },
                                ]}
                            >
                                {tab.label}
                            </Text>
                        </Pressable>

                        <View
                            style={[
                                styles.underline,
                                {
                                    backgroundColor: isSelected
                                        ? theme.text
                                        : theme.backgroundElement,
                                },
                            ]}
                        />
                    </View>
                );
            })}
        </View>
    );
}

const styles = StyleSheet.create({
    container: {
        flexDirection: 'row',
        width: '100%',
        alignSelf: 'stretch',
    },
    tabContainer: {
        flexShrink: 0,
    },
    tab: {
        width: '100%',
        minHeight: 48,
        paddingHorizontal: 4,
        paddingVertical: 12,
        alignItems: 'center',
        justifyContent: 'center',
    },
    label: {
        fontSize: 14,
        textAlign: 'center',
    },
    underline: {
        width: '100%',
        height: 3,
    },
});