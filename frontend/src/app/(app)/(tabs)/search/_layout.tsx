import { Stack } from 'expo-router';
import { Platform } from 'react-native';

import { useTheme } from '@/hooks/use-theme';

export default function SearchLayout() {
    const theme = useTheme();

    return (
        <Stack screenOptions={{ headerShown: false }}>
            <Stack.Screen
                name="[type]/[id]"
                options={{
                    headerShown: Platform.OS !== 'web',
                    title: '',
                    headerStyle: { backgroundColor: theme.background },
                    headerTintColor: theme.text,
                    headerShadowVisible: false,
                    headerBackButtonDisplayMode: 'minimal',
                }}
            />
        </Stack>
    );
}
