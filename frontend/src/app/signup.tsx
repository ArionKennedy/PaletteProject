import { AuthScreen } from '@/components/auth-screen';
import { SignUpForm } from '@/components/sign-up-form';
 
export default function SignUpScreen() {
  return (
    <AuthScreen>
      <SignUpForm />
    </AuthScreen>
  );
}