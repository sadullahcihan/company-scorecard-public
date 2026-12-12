/**
 * Advisory plan arithmetic in whole kuruş (integers), so 0,10 + 0,20 is exactly 0,30. The API decides;
 * this only drives the difference bar and the disabled save (spec 0009, requirement 4).
 */
export function toKurus(amount: number): number {
  return Math.round(amount * 100);
}

export function sumKurus(amounts: readonly (number | null)[]): number {
  return amounts.reduce<number>((sum, amount) => sum + (amount === null ? 0 : toKurus(amount)), 0);
}

/** Contract minus plan in kuruş: positive = the plan is short, negative = it is over. */
export function differenceKurus(contract: number, amounts: readonly (number | null)[]): number {
  return toKurus(contract) - sumKurus(amounts);
}

/** `₺40.000` for whole lira, `₺0,01` when kuruş exist; always the absolute value. */
export function formatKurus(kurus: number): string {
  const absolute = Math.abs(kurus);
  const lira = Math.floor(absolute / 100);
  const rest = absolute % 100;
  const whole = new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 0 }).format(lira);
  return `₺${whole}${rest === 0 ? '' : `,${String(rest).padStart(2, '0')}`}`;
}
