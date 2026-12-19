import { useCallback, useState, type FocusEvent } from 'react';

/** Bỏ qua khi đang bấm chuột vào một nút: dòng lỗi chen vào sẽ đẩy nút đi và làm mất cú bấm. */
export const leftField = ({ relatedTarget }: FocusEvent) =>
  !(relatedTarget instanceof HTMLButtonElement && relatedTarget.matches(':active'));

/** Các ô đã rời khỏi ít nhất một lần, để chỉ báo lỗi ở những ô người dùng đã nhập xong. */
export function useTouched<F extends string>() {
  const [touched, setTouched] = useState<ReadonlySet<F>>(() => new Set());
  const touch = useCallback((field: F) => setTouched((current) => (current.has(field) ? current : new Set(current).add(field))), []);
  const reset = useCallback((fields: Iterable<F> = []) => setTouched(new Set(fields)), []);
  return { touched, touch, reset };
}

/** Đưa con trỏ tới ô lỗi đầu tiên sau khi lỗi được hiển thị; có hộp thoại đang mở thì chỉ tìm trong hộp thoại. */
export const focusFirstError = () =>
  window.requestAnimationFrame(() => (document.querySelector('.dialog') ?? document).querySelector<HTMLElement>('[aria-invalid="true"]')?.focus());
