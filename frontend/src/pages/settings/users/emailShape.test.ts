import { describe, expect, it } from 'vitest';
import { emailShapeOk } from './emailShape';

describe('emailShape', () => {
  it.each(['a@b.co', 'Mert.Kaya+x@Boreas.Example.com', '  mert@boreas.example  '])('AC3_accepts_%s', (email) => {
    expect(emailShapeOk(email)).toBe(true);
  });

  it.each([
    '',
    'mert.example.com',
    'mert@@example.com',
    'a@b@c.com',
    '@example.com',
    'mert@example',
    'mert@.com',
    'mert@example.',
    'me rt@example.com',
    'mert@exa mple.com',
  ])('AC3_refuses_%s', (email) => {
    expect(emailShapeOk(email)).toBe(false);
  });
});
