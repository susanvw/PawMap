// The API's rules for contact details (api/FoundPetValidation.cs), so a typo shows up before the
// photo is uploaded (spec 0016). Change them together.

export const MAX_PHONE = 30;
export const MAX_EMAIL = 254;

export function phoneError(value: string): string | null {
  const phone = value.trim();
  if (!phone) return null;
  const digits = phone.replace(/[^0-9]/g, '').length;
  if (!/^[0-9 +\-()]+$/.test(phone)) return 'Use only digits, spaces, +, -, ( and ).';
  if (digits < 7 || digits > 20 || phone.length > MAX_PHONE) return 'A phone number has 7 to 20 digits.';
  return null;
}

export function emailError(value: string): string | null {
  const email = value.trim();
  if (!email) return null;
  return email.length <= MAX_EMAIL && /^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(email)
    ? null
    : 'This doesn’t look like an email address.';
}
