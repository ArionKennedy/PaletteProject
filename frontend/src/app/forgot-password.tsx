import { ForgotPasswordForm } from '@/components/forgot-password-form';
import { ScrollView, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
 
export default function ForgotPasswordScreen() {
  return (
    <SafeAreaView className="flex-1 bg-background">
      <ScrollView
        className="flex-1"
        contentContainerStyle={{ flexGrow: 1 }}
        keyboardShouldPersistTaps="handled"
        showsVerticalScrollIndicator={false}>
        <View className="flex-1 items-center justify-center p-4">
          <View className="w-full max-w-sm">
            <ForgotPasswordForm />
          </View>
        </View>
      </ScrollView>
    </SafeAreaView>
  );
}