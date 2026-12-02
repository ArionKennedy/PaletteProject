
import { useState } from 'react';
import { View, StyleSheet } from 'react-native';

import { Input } from '@/components/ui/input';
import { useTheme } from '@/hooks/use-theme';

type SearchBarProps = {
    onSubmitSearch: (query: string) => void;
};

export default function SearchBar({
    onSubmitSearch,
}: SearchBarProps) {
    const theme = useTheme();

    const [searchQuery, setSearchQuery] = useState('');

    function handleSearchSubmit() {
        if (searchQuery) {
            onSubmitSearch(searchQuery);
        }
    }

    return (
        <View style={styles.container}>
            <Input
                id="searchBar"
                placeholder="Search..."
                placeholderTextColor={theme.textSecondary}
                className="focus-visible:border-input focus-visible:ring-0"
                keyboardType="default"
                autoCapitalize="none"
                onSubmitEditing={handleSearchSubmit}
                returnKeyType="search"
                submitBehavior="blurAndSubmit"
                onChangeText={setSearchQuery}
                style={[
                    styles.input,
                    {
                        backgroundColor: theme.backgroundElement,
                        borderColor: theme.backgroundElement,
                        color: theme.text,
                    },
                ]}
            />
        </View>
    );
}

const styles = StyleSheet.create({
    container: {
        width: '100%',
    },
    input: {
        width: '100%',
        borderWidth: 1,
        borderRadius: 8,
    },
});