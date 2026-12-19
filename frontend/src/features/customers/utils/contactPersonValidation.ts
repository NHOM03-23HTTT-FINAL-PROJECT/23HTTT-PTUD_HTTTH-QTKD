import { EMAIL_MAX_LENGTH, EMAIL_MESSAGE, PHONE_MAX_LENGTH, PHONE_MESSAGE, isEmail, isPhone } from '@/utils/contactRules';
import type { PersonFields } from '../api/customerDirectoryApi';

/** Giới hạn độ dài của backend. */
export const PERSON_MAX_LENGTH = { name: 200, title: 150, role: 150, email: EMAIL_MAX_LENGTH, phone: PHONE_MAX_LENGTH } as const;

export const MISSING_CHANNEL_MESSAGE = 'Nhập điện thoại hoặc email của người liên hệ.';

export function validatePerson(person: PersonFields): Partial<Record<keyof PersonFields, string>> {
  const errors: Partial<Record<keyof PersonFields, string>> = {};
  const email = person.email.trim();
  const phone = person.phone.trim();
  if (!person.name.trim()) errors.name = 'Nhập họ và tên người liên hệ.';
  if (!email && !phone) { errors.email = MISSING_CHANNEL_MESSAGE; errors.phone = MISSING_CHANNEL_MESSAGE; }
  if (email && !isEmail(email)) errors.email = EMAIL_MESSAGE;
  if (phone && !isPhone(phone)) errors.phone = PHONE_MESSAGE;
  return errors;
}
