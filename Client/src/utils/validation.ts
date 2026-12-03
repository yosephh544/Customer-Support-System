/**
 * Validation utilities for phone numbers and email addresses.
 */

// RFC 5322 compliant email regex pattern
const EMAIL_REGEX = /^[a-zA-Z0-9.!#$%&'*+/=?^_`{|}~-]+@[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?(?:\.[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?)+$/;

// Phone characters allowed: digits, spaces, dashes, parentheses, and leading '+'
const PHONE_CHARS_REGEX = /^\+?[0-9\s\-()]+$/;
// Ethiopian mobile formats: local 09XXXXXXXX or international +2519XXXXXXXX
const ETHIOPIAN_LOCAL_DIGITS_REGEX = /^09\d{8}$/;
const ETHIOPIAN_INTL_DIGITS_REGEX = /^2519\d{8}$/;

/**
 * Checks if an email string is well-formed.
 */
export function isValidEmail(email: string): boolean {
  if (!email) return false;
  const trimmed = email.trim();
  return EMAIL_REGEX.test(trimmed);
}

/**
 * Validates an email field and returns a user-friendly error message, or null if valid.
 */
export function validateEmail(email?: string | null, required: boolean = false): string | null {
  const value = (email || '').trim();
  if (!value) {
    return required ? 'Email address is required.' : null;
  }
  if (!EMAIL_REGEX.test(value)) {
    return 'Please enter a valid email address (e.g., name@domain.com).';
  }
  return null;
}

/**
 * Checks if a phone number is a valid Ethiopian mobile number:
 * - Local format: 09 followed by 8 digits (10 digits total)
 * - International format: +2519 followed by 8 digits (12 digits total)
 */
export function isValidPhone(phone: string): boolean {
  if (!phone) return false;
  const trimmed = phone.trim();
  if (!PHONE_CHARS_REGEX.test(trimmed)) return false;
  const digits = trimmed.replace(/\D/g, '');
  return trimmed.startsWith('+')
    ? ETHIOPIAN_INTL_DIGITS_REGEX.test(digits)
    : ETHIOPIAN_LOCAL_DIGITS_REGEX.test(digits);
}

/**
 * Normalizes phone input to digits with an optional leading '+', capping the
 * length so the 09* (local) and +251* (international) formats cannot overflow.
 */
export function sanitizePhoneInput(value: string): string {
  if (!value) return '';
  const trimmedStart = value.trimStart();
  const hasLeadingPlus = trimmedStart.startsWith('+');
  const digits = (hasLeadingPlus ? trimmedStart.slice(1) : trimmedStart).replace(/\D/g, '');
  const capped = digits.startsWith('09') ? digits.slice(0, 10) : digits.slice(0, 12);
  return hasLeadingPlus ? `+${capped}` : capped;
}

/**
 * Validates a phone field and returns a user-friendly error message, or null if valid.
 */
export function validatePhone(phone?: string | null, required: boolean = false): string | null {
  const value = (phone || '').trim();
  if (!value) {
    return required ? 'Phone number is required.' : null;
  }

  if (!PHONE_CHARS_REGEX.test(value)) {
    return 'Phone number can only contain digits, spaces, hyphens, and an optional leading "+".';
  }

  const digits = value.replace(/\D/g, '');
  if (!digits) {
    return 'Enter a valid Ethiopian phone number (09XXXXXXXX or +2519XXXXXXXX).';
  }

  if (value.startsWith('+')) {
    if (!ETHIOPIAN_INTL_DIGITS_REGEX.test(digits)) {
      return 'International numbers must use +2519 followed by 8 digits (e.g., +251912345678).';
    }
    return null;
  }

  if (digits.startsWith('09')) {
    if (!ETHIOPIAN_LOCAL_DIGITS_REGEX.test(digits)) {
      return 'Phone numbers starting with 09 must have exactly 10 digits (e.g., 0912345678).';
    }
    return null;
  }

  return 'Enter a valid Ethiopian phone number: 09XXXXXXXX or +2519XXXXXXXX.';
}

