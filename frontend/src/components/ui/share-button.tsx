import { Pressable, StyleSheet } from 'react-native';
import { GlassView } from 'expo-glass-effect';
import { Share } from 'lucide-react-native';
import { useTheme } from '@/hooks/use-theme';

type ShareButtonProps = {
    onShare: () => Promise<void>;
};

export function ShareButton({onShare}: ShareButtonProps) {
    const theme = useTheme();

    return (
        <GlassView isInteractive style={styles.button}>
            <Pressable onPress={onShare} style={styles.pressable}>
                <Share size={20} color={theme.text} />
            </Pressable>
        </GlassView>
    );
}

const styles = StyleSheet.create({
    button: {
        borderRadius: 500, 
        overflow: 'hidden', 
    },
    pressable: {
        width: 44,
        height: 44, 
        alignItems: 'center', 
        justifyContent: 'center', 
    },
});