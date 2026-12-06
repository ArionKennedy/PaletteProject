import { AuthScreen } from '@/components/auth-screen';
import { ResetPasswordForm } from '@/components/reset-password-form';
 
export default function ForgotPasswordScreen() {
  return (
    <AuthScreen>
      <ResetPasswordForm />
    </AuthScreen>
  );
}