import { forwardRef, useEffect, useImperativeHandle, useLayoutEffect, useRef, useState, type FocusEvent, type InputHTMLAttributes, type KeyboardEvent } from 'react';
import { Icon } from '@/components/icon/Icon';
import { calendarDays, completeTyping, DATE_PLACEHOLDER, formatDateText, normalizeIso, parseDateText, shiftDate, vietnamNow, type DateKind } from './dateText';
import './DateInput.css';

type DateInputProps = Omit<InputHTMLAttributes<HTMLInputElement>, 'type' | 'value' | 'defaultValue' | 'min' | 'max'> & {
  type: DateKind; value?: string; defaultValue?: string; min?: string; max?: string;
};

const WEEKDAYS = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'];
const numbers = (count: number) => Array.from({ length: count }, (_, index) => String(index).padStart(2, '0'));

/**
 * Ô chọn ngày, tháng hoặc ngày giờ hiển thị tiếng Việt, không phụ thuộc ngôn ngữ trình duyệt.
 * Ô gốc được giữ ẩn để nơi dùng vẫn nhận `value`, `onChange` và dữ liệu form dạng ISO như trước.
 */
export const DateInput = forwardRef<HTMLInputElement, DateInputProps>(function DateInput(
  { type, value, defaultValue, min, max, onChange, onBlur, name, required, disabled, readOnly, step: _step, className, ...textProps }, ref,
) {
  const [own, setOwn] = useState(defaultValue ?? '');
  const iso = normalizeIso(value ?? own);
  const [text, setText] = useState(() => formatDateText(type, iso));
  const [open, setOpen] = useState(false);
  const [cursor, setCursor] = useState('');
  const [pickMonth, setPickMonth] = useState(false);
  const root = useRef<HTMLSpanElement>(null);
  const textInput = useRef<HTMLInputElement>(null);
  const nativeInput = useRef<HTMLInputElement>(null);
  const popup = useRef<HTMLDivElement>(null);
  const moveFocus = useRef(false);
  useImperativeHandle(ref, () => textInput.current!);

  const months = type === 'month' || pickMonth;
  const size = type === 'month' ? 7 : 10;
  const parsed = parseDateText(type, text);

  useEffect(() => {
    setText(current => parseDateText(type, current) === iso ? current : formatDateText(type, iso));
  }, [iso, type]);

  useEffect(() => {
    const low = min && parsed && parsed < min;
    const high = max && parsed && parsed > max;
    textInput.current?.setCustomValidity(text.trim() && !parsed ? `Nhập đúng dạng ${DATE_PLACEHOLDER[type]}.`
      : required && !parsed ? (type === 'month' ? 'Vui lòng chọn tháng.' : 'Vui lòng chọn ngày.')
        : low ? `Không được trước ${formatDateText(type, min)}.` : high ? `Không được sau ${formatDateText(type, max)}.` : '');
  }, [text, parsed, min, max, required, type]);

  useLayoutEffect(() => {
    if (!open || !popup.current || !root.current) return;
    const anchor = root.current.getBoundingClientRect();
    const { offsetWidth, offsetHeight, style } = popup.current;
    style.left = `${Math.max(8, Math.min(anchor.left, window.innerWidth - offsetWidth - 8))}px`;
    style.top = `${anchor.bottom + offsetHeight + 8 > window.innerHeight ? Math.max(8, anchor.top - offsetHeight - 4) : anchor.bottom + 4}px`;
    if (moveFocus.current) focusCursor();
    moveFocus.current = false;
  });

  useEffect(() => {
    if (!open) return;
    const close = (event: Event) => { if (!popup.current?.contains(event.target as Node)) setOpen(false); };
    const resize = () => setOpen(false);
    window.addEventListener('scroll', close, true);
    window.addEventListener('resize', resize);
    return () => { window.removeEventListener('scroll', close, true); window.removeEventListener('resize', resize); };
  }, [open]);

  function focusCursor() { popup.current?.querySelector<HTMLElement>('[data-cursor="true"]')?.focus(); }
  /** Ghi vào ô gốc rồi phát sự kiện để `onChange` của nơi dùng chạy như khi người dùng nhập trực tiếp. */
  function emit(next: string) {
    const input = nativeInput.current;
    if (!input || normalizeIso(input.value) === next) return;
    Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')?.set?.call(input, next);
    input.dispatchEvent(new Event('input', { bubbles: true }));
  }
  function choose(next: string, keepOpen = false) {
    setText(formatDateText(type, next));
    emit(next);
    if (keepOpen) return;
    setOpen(false);
    textInput.current?.focus();
  }
  function show(focus: boolean) {
    if (disabled || readOnly) return;
    if (open) { if (focus) focusCursor(); return; }
    const start = parsed || vietnamNow();
    const date = type === 'month' ? `${start.slice(0, 7)}-01` : start.slice(0, 10);
    const limit = (bound: string) => type === 'month' ? `${bound.slice(0, 7)}-01` : bound.slice(0, 10);
    setCursor(min && date < limit(min) ? limit(min) : max && date > limit(max) ? limit(max) : date);
    setPickMonth(false);
    moveFocus.current = focus;
    if (!focus) textInput.current?.focus();
    setOpen(true);
  }
  const blocked = (key: string) => Boolean((min && key < min.slice(0, key.length)) || (max && key > max.slice(0, key.length)));
  const time = parsed.slice(11, 16) || '00:00';
  const pickDay = (date: string) => type === 'datetime-local' ? choose(`${date}T${time}`, true) : choose(date);
  function pickMonthKey(key: string) {
    if (type === 'month') choose(key);
    else { setCursor(shiftDate(`${key}-01`, {})); setPickMonth(false); }
  }

  function handleKey(event: KeyboardEvent) {
    if (event.key === 'Escape' && open) {
      event.preventDefault(); event.stopPropagation();
      setOpen(false); textInput.current?.focus();
      return;
    }
    if (event.target === textInput.current) {
      if (event.key === 'ArrowDown') { event.preventDefault(); show(true); }
      return;
    }
    if (!(event.target instanceof HTMLElement) || !event.target.dataset.key) return;
    const moves: Record<string, { days?: number; months?: number }> = months
      ? { ArrowLeft: { months: -1 }, ArrowRight: { months: 1 }, ArrowUp: { months: -3 }, ArrowDown: { months: 3 }, PageUp: { months: -12 }, PageDown: { months: 12 } }
      : { ArrowLeft: { days: -1 }, ArrowRight: { days: 1 }, ArrowUp: { days: -7 }, ArrowDown: { days: 7 }, PageUp: { months: -1 }, PageDown: { months: 1 } };
    const move = moves[event.key];
    if (!move) return;
    event.preventDefault();
    moveFocus.current = true;
    setCursor(shiftDate(cursor, move));
  }

  const today = vietnamNow();
  const cells = !open ? [] : months ? numbers(13).slice(1).map(month => `${cursor.slice(0, 4)}-${month}`) : calendarDays(cursor);
  const selected = parsed.slice(0, months ? 7 : 10);
  const title = open && (months ? `Năm ${cursor.slice(0, 4)}` : `Tháng ${Number(cursor.slice(5, 7))}, ${cursor.slice(0, 4)}`);

  return <span ref={root} className="date-input" onKeyDown={handleKey} onBlur={event => {
    if (event.currentTarget.contains(event.relatedTarget)) return;
    setOpen(false);
    onBlur?.(event as FocusEvent<HTMLInputElement>);
  }}>
    <input {...textProps} ref={textInput} type="text" inputMode={type === 'datetime-local' ? 'text' : 'numeric'} autoComplete="off" maxLength={19}
      className={className ? `date-input__text ${className}` : 'date-input__text'} placeholder={DATE_PLACEHOLDER[type]}
      value={text} disabled={disabled} readOnly={readOnly} aria-required={required || undefined} onChange={event => {
        const next = completeTyping(type, text, event.target.value);
        setText(next);
        emit(parseDateText(type, next));
      }} />
    <input ref={nativeInput} type={type} step={type === 'datetime-local' ? 1 : undefined} name={name} value={iso} disabled={disabled} readOnly={readOnly}
      tabIndex={-1} aria-hidden="true" onChange={event => { setOwn(event.target.value); onChange?.(event); }}
      style={{ position: 'absolute', bottom: 0, left: 0, width: 1, height: 1, minWidth: 0, minHeight: 0, padding: 0, border: 0, opacity: 0, pointerEvents: 'none' }} />
    <button type="button" className="date-input__toggle" aria-label={type === 'month' ? 'Chọn tháng' : 'Chọn ngày'} aria-haspopup="dialog" aria-expanded={open}
      disabled={disabled || readOnly} onClick={() => open ? setOpen(false) : show(false)}><Icon name="calendar" size={16} /></button>
    {open && <div ref={popup} className="date-popup" role="dialog" aria-label={type === 'month' ? 'Lịch chọn tháng' : 'Lịch chọn ngày'}
      onMouseDown={event => { if (!(event.target instanceof HTMLSelectElement)) event.preventDefault(); }}>
      <div className="date-popup__head">
        <button type="button" className="date-popup__nav date-popup__nav--previous" aria-label={months ? 'Năm trước' : 'Tháng trước'}
          onClick={() => setCursor(shiftDate(cursor, { months: months ? -12 : -1 }))}><Icon name="chevron" size={14} /></button>
        {type === 'month' ? <strong aria-live="polite">{title}</strong>
          : <button type="button" className="date-popup__title" aria-live="polite" onClick={() => setPickMonth(current => !current)}>{title}</button>}
        <button type="button" className="date-popup__nav date-popup__nav--next" aria-label={months ? 'Năm sau' : 'Tháng sau'}
          onClick={() => setCursor(shiftDate(cursor, { months: months ? 12 : 1 }))}><Icon name="chevron" size={14} /></button>
      </div>
      <div className={months ? 'date-popup__grid date-popup__grid--months' : 'date-popup__grid'}>
        {!months && WEEKDAYS.map(day => <span key={day} className="date-popup__weekday">{day}</span>)}
        {cells.map(key => <button key={key} type="button" data-key={key} data-cursor={cursor.startsWith(key)} tabIndex={cursor.startsWith(key) ? 0 : -1}
          className={['date-popup__cell', key === selected && 'date-popup__cell--selected', today.startsWith(key) && 'date-popup__cell--today',
            !months && key.slice(0, 7) !== cursor.slice(0, 7) && 'date-popup__cell--outside'].filter(Boolean).join(' ')}
          aria-label={months ? `Tháng ${Number(key.slice(5))}, ${key.slice(0, 4)}` : formatDateText('date', key)} aria-pressed={key === selected}
          disabled={blocked(key)} onClick={() => months ? pickMonthKey(key) : pickDay(key)}>
          {months ? `Thg ${Number(key.slice(5))}` : Number(key.slice(8))}
        </button>)}
      </div>
      {type === 'datetime-local' && <div className="date-popup__time">Giờ
        {[numbers(24), numbers(60)].map((options, index) => <select key={index} aria-label={index ? 'Phút' : 'Giờ'} value={time.split(':')[index]} disabled={!parsed}
          onChange={event => {
            event.stopPropagation();
            const parts = time.split(':');
            parts[index] = event.target.value;
            choose(`${parsed.slice(0, 10)}T${parts.join(':')}`, true);
          }}>{options.map(option => <option key={option}>{option}</option>)}</select>)}
      </div>}
      <div className="date-popup__foot">
        <button type="button" onClick={() => { setText(''); emit(''); setOpen(false); textInput.current?.focus(); }}>Xóa</button>
        <button type="button" disabled={blocked(today.slice(0, size))}
          onClick={() => choose(type === 'datetime-local' ? today : today.slice(0, size))}>{type === 'month' ? 'Tháng này' : type === 'date' ? 'Hôm nay' : 'Bây giờ'}</button>
      </div>
    </div>}
  </span>;
});
