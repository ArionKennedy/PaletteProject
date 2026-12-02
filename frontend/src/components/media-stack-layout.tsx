import { Stack } from 'expo-router';
import { Platform } from 'react-native';
import { useTheme } from '@/hooks/use-theme';

export default function MediaStackLayout() {

    const theme = useTheme();

  return (
    <Stack
        screenOptions={{
            headerShown: Platform.OS !== 'web',
            headerStyle: {backgroundColor: theme.background},
            headerTintColor: theme.text,
            headerShadowVisible: false,
            contentStyle: {backgroundColor: theme.background},
            headerBackButtonDisplayMode: 'minimal'
        }}>
      <Stack.Screen name="index" options={{ headerShown: false }} />
      <Stack.Screen name="[id]" options={{ title: '' }} />
    </Stack>
  );
}
