import {
    Tabs,
    TabList,
    TabTrigger,
    TabSlot,
    type TabTriggerSlotProps,
    type TabListProps,
} from 'expo-router/ui';

import {
    Compass,
    Search,
    LibraryBig,
    type LucideIcon,
} from 'lucide-react-native';

import {
    Platform,
    Pressable,
    StyleSheet,
    Text,
    View,
} from 'react-native';

import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { useTheme } from '@/hooks/use-theme';
import { MaxContentWidth, Spacing } from '@/lib/theme';
import { UserMenu } from '@/components/user-menu';

const isWeb = Platform.OS === 'web';

export default function AppTabs() {
    const theme = useTheme();

    return (
        <Tabs
            style={[
                styles.container,
                { backgroundColor: theme.background },
            ]}
        >
            <TabSlot
                style={[
                    styles.content,
                    { backgroundColor: theme.background },
                ]}
            />

            <TabList asChild>
                <CustomTabList>
                    <TabTrigger
                        name="explore"
                        href="/(app)/(tabs)/explore"
                        asChild
                    >
                        <TabButton icon={Compass}>
                            Explore
                        </TabButton>
                    </TabTrigger>

                    <TabTrigger
                        name="search"
                        href="/(app)/(tabs)/search"
                        asChild
                    >
                        <TabButton icon={Search}>
                            Search
                        </TabButton>
                    </TabTrigger>

                    <TabTrigger
                        name="my-library"
                        href="/(app)/(tabs)/my-library"
                        asChild
                    >
                        <TabButton icon={LibraryBig}>
                            My Library
                        </TabButton>
                    </TabTrigger>
                </CustomTabList>
            </TabList>
        </Tabs>
    );
}

type TabButtonProps =
    Omit<TabTriggerSlotProps, 'ref'> &
    React.RefAttributes<
        React.ComponentRef<typeof Pressable>
    > & {
        icon: LucideIcon;
    };

export function TabButton({
    children,
    isFocused,
    icon: Icon,
    ...props
}: TabButtonProps) {
    const theme = useTheme();

    const color = isFocused
        ? theme.text
        : theme.textSecondary;

    return (
        <View style={styles.tabButtonContainer}>
            <Pressable
                {...props}
                accessibilityRole="tab"
                accessibilityState={{
                    selected: Boolean(isFocused),
                }}
                style={styles.tabButton}
            >
                <View
                    style={[
                        styles.tabButtonContent,
                        isWeb
                            ? styles.webTabButton
                            : styles.mobileTabButton,
                    ]}
                >
                    <Icon
                        size={isWeb ? 20 : 24}
                        color={color}
                        strokeWidth={isFocused ? 2.5 : 2}
                    />

                    <Text
                        numberOfLines={1}
                        style={[
                            styles.tabLabel,
                            {
                                color,
                                fontWeight: isFocused
                                    ? '700'
                                    : '500',
                            },
                        ]}
                    >
                        {children}
                    </Text>
                </View>
            </Pressable>
        </View>
    );
}

export function CustomTabList({
    children,
    ...props
}: TabListProps) {
    const theme = useTheme();
    const insets = useSafeAreaInsets();

    return (
        <View
            {...props}
            style={[
                styles.tabListContainer,
                isWeb
                    ? styles.webTabList
                    : styles.mobileTabList,
                {
                    backgroundColor: theme.background,
                    borderColor: theme.backgroundElement,
                    paddingBottom: isWeb
                        ? Spacing.two
                        : Math.max(insets.bottom, Spacing.two),
                },
            ]}
        >
            <View style={styles.innerContainer}>
                {isWeb && (
                    <Text
                        style={[
                            styles.brandText,
                            { color: theme.text },
                        ]}
                    >
                        Palette
                    </Text>
                )}

                <View style={styles.navigation}>
                    {children}
                </View>

                {isWeb && <UserMenu />}
            </View>
        </View>
    );
}

const styles = StyleSheet.create({
    container: {
        flex: 1,
        width: '100%',
    },
    content: {
        flex: 1,
        width: '100%',
    },
    tabListContainer: {
        width: '100%',
        alignItems: 'center',
        zIndex: 10,
    },
    webTabList: {
        position: 'absolute',
        top: 0,
        left: 0,
        borderBottomWidth: 1,
        paddingTop: Spacing.two,
        paddingHorizontal: Spacing.three,
    },
    mobileTabList: {
        borderTopWidth: 1,
        paddingTop: Spacing.two,
    },
    innerContainer: {
        width: '100%',
        maxWidth: MaxContentWidth,
        flexDirection: 'row',
        alignItems: 'center',
        gap: Spacing.three,
    },
    navigation: {
        flex: 1,
        flexDirection: 'row',
        alignItems: 'center',
    },
    brandText: {
        fontSize: 16,
        fontWeight: '700',
    },
    tabButtonContainer: {
        width: '33.333333%',
        flexShrink: 0,
    },
    tabButton: {
        width: '100%',
        minHeight: 48,
        justifyContent: 'center',
        alignItems: 'center',
    },
    tabButtonContent: {
        alignItems: 'center',
        justifyContent: 'center',
    },
    webTabButton: {
        flexDirection: 'row',
        gap: Spacing.two,
        paddingHorizontal: Spacing.three,
    },
    mobileTabButton: {
        flexDirection: 'column',
        gap: Spacing.one,
    },
    tabLabel: {
        fontSize: isWeb ? 14 : 12,
        textAlign: 'center',
    },
});