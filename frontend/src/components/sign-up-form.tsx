import { Button } from '@/components/ui/button';
import {
  Card,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from '@/components/ui/card';
import { Input } from '@/components/ui/input';
import { NewPasswordField } from '@/components/new-password-field';
import { meetsPasswordRequirements } from '@/lib/password-rules';
import { Label } from '@/components/ui/label';
import { Text } from '@/components/ui/text';
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert';
import { AlertCircleIcon } from 'lucide-react-native';
import { router } from 'expo-router';
import { useState, useRef } from 'react';
import { useUpdateEffect } from '@/hooks/UseUpdateEffect';
import {
  ActivityIndicator,
  Keyboard,
  Platform,
  Pressable,
  type TextInputInstance,
  TouchableWithoutFeedback,
  View,
} from 'react-native';
import { useAuth, useSignUp } from '@clerk/expo';
import { clerkErrorsToPageErrors, validateEmail } from '@/lib/validation';

export function SignUpForm() {
  const { isLoaded } = useAuth();
  const { signUp, errors, fetchStatus } = useSignUp();

  const [emailAddress, setEmailAddress] = useState('');
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [hasValidatedEmail, setHasValidatedEmail] = useState(false);
  const [hasSubmittedInvalidPassword, setHasSubmittedInvalidPassword] = useState(false);
  const [pageErrors, setPageErrors] = useState<Record<string, string>>({});

  const usernameInputRef = useRef<TextInputInstance>(null);
  const passwordInputRef = useRef<TextInputInstance>(null);

  const emailError = validateEmail(emailAddress);
  const visibleEmailError = hasValidatedEmail ? emailError : null;
  const passwordMeetsRequirements = meetsPasswordRequirements(password);
  const showPasswordRequirementsError = hasSubmittedInvalidPassword && !passwordMeetsRequirements;
  const canSubmit = !emailError && passwordMeetsRequirements && fetchStatus !== 'fetching';

  function onEmailChange(nextEmail: string) {
    setEmailAddress(nextEmail);
    setPageErrors(previous => previous.emailAddress ? { ...previous, emailAddress: '' } : previous);
  }

  function onEmailSubmitEditing() {
    setHasValidatedEmail(true);
    usernameInputRef.current?.focus();
  }

  function onUsernameSubmitEditing() {
    passwordInputRef.current?.focus();  
  }

  useUpdateEffect(() => {
    setPageErrors(clerkErrorsToPageErrors(errors));
  }, [errors]);

  async function onSubmit() {
    if (!canSubmit) {
      setHasValidatedEmail(true);
      if (!passwordMeetsRequirements) {
        setHasSubmittedInvalidPassword(true);
      }
      return;
    }

    setPageErrors({});
    const { error } = await signUp.password({ emailAddress, password, username });
    if (error) {
      console.error(JSON.stringify(error, null, 2));
      console.error(JSON.stringify(errors, null, 2));
      return;
    }

    if(signUp.status === 'complete'){
      await signUp.finalize({
        navigate: () => {
          router.replace('/(app)/(tabs)/movies');
        },
      })

    }
     else {
      console.error('Sign-up attempt not complete:', signUp);
    }
  }

  if (!isLoaded) {
    return (
      <View className="items-center gap-3">
        <ActivityIndicator />
      </View>
    );
  }

  const form = (
    <View className="gap-6">
      <Card className="border-border/0 sm:border-border shadow-none sm:shadow-sm sm:shadow-black/5">
        <CardHeader>
          <CardTitle className="text-center text-xl sm:text-left">Create Your Palette Account</CardTitle>
          <CardDescription className="text-center sm:text-left">
            Welcome! Please fill in the details below to get started.
          </CardDescription>

          {pageErrors?.global &&
            <Alert variant="destructive" icon={AlertCircleIcon}>
              <AlertTitle>Unable to Sign Up</AlertTitle>
              <AlertDescription>
                {pageErrors?.global}
              </AlertDescription>
            </Alert>
          }
        </CardHeader>

        <CardContent className="gap-6">
          <View className="gap-6">
            <View className="gap-1.5">
              <Label htmlFor="email">Email</Label>
              <Input
                id="email"
                testID="email-input"
                placeholder="m@example.com"
                keyboardType="email-address"
                autoComplete="email"
                autoCapitalize="none"
                onSubmitEditing={onEmailSubmitEditing}
                returnKeyType="next"
                submitBehavior="submit"
                onBlur={() => setHasValidatedEmail(true)}
                onChangeText={onEmailChange}
                aria-invalid={Boolean(visibleEmailError || pageErrors.emailAddress)}
              />

              {visibleEmailError ? (
                <Text className="text-sm text-destructive" accessibilityLiveRegion="polite">
                  {visibleEmailError}
                </Text>
              ) : pageErrors.emailAddress ? (
                <Alert variant="destructive" icon={AlertCircleIcon}>
                  <AlertTitle>Unable to Sign Up</AlertTitle>
                  <AlertDescription>
                    {pageErrors.emailAddress}
                  </AlertDescription>
                </Alert>
              ) : null}
            </View>

            <View className="gap-1.5">
              <View className="flex-row items-center">
                <Label htmlFor="username">Username</Label>
              </View>
              <Input
                ref={usernameInputRef}
                id="username"
                testID="username-input"
                placeholder=""
                autoComplete="username"
                onSubmitEditing={onUsernameSubmitEditing}
                returnKeyType="next"
                submitBehavior="submit"
                onChangeText={setUsername}
              />

              {pageErrors?.username && 
                <Alert variant="destructive" icon={AlertCircleIcon}>
                  <AlertTitle>Unable to Sign Up</AlertTitle>
                  <AlertDescription>
                    {pageErrors?.username}
                  </AlertDescription>
                </Alert>
              }
            </View>

            <View className="gap-1.5">
              <NewPasswordField
                ref={passwordInputRef}
                id="password"
                testID="password-input"
                secureTextEntry
                label="Password"
                value={password}
                returnKeyType="send"
                onSubmitEditing={onSubmit}
                onChangeText={setPassword}
                aria-invalid={showPasswordRequirementsError || Boolean(pageErrors.password)}
              />

              {showPasswordRequirementsError ? (
                <Text className="text-sm text-destructive" accessibilityLiveRegion="polite">
                  Meet the password requirements above to continue.
                </Text>
              ) : pageErrors.password ? (
                <Alert variant="destructive" icon={AlertCircleIcon}>
                  <AlertTitle>Unable to Sign Up</AlertTitle>
                  <AlertDescription>
                    {pageErrors.password}
                  </AlertDescription>
                </Alert>
              ) : null}
            </View>
            <Button className="w-full" onPress={onSubmit} disabled={!canSubmit}>
              <Text>Continue</Text>
            </Button>
          </View>
          <View className="flex-row items-center justify-center">
            <Text className="text-sm">Already have an account? </Text>
            <Pressable
              onPress={() => {
                router.replace('/login');
              }}>
              <Text className="text-sm underline underline-offset-4">Sign in</Text>
            </Pressable>
          </View>
        </CardContent>
      </Card>
    </View>
  );

  if (Platform.OS === 'web') {
    return form;
  }

  return (
    <TouchableWithoutFeedback onPress={() => Keyboard.dismiss()} accessible={false}>
      {form}
    </TouchableWithoutFeedback>
  );
}
