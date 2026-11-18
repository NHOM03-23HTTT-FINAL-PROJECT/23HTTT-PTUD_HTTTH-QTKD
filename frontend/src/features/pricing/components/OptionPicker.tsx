import { useEffect, useId, useRef, useState } from 'react';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';

export type PickerOption = { value: string; label: string; sub?: string; badge?: { label: string; tone: BadgeTone } };

type Props = {
  label: string;
  placeholder: string;
  options: PickerOption[];
  value: string;
  onChange: (value: string) => void;
  searchPlaceholder: string;
  required?: boolean;
  disabled?: boolean;
  error?: string;
  footer?: string;
};

/** Hộp chọn có tìm kiếm theo frame 01.1: biểu tượng, nhãn, badge trạng thái; danh sách có dòng phụ và chân ghi chú. */
export function OptionPicker({ label, placeholder, options, value, onChange, searchPlaceholder, required, disabled, error, footer }: Props) {
  const id = useId();
  const root = useRef<HTMLDivElement>(null);
  const [open, setOpen] = useState(false);
  const [keyword, setKeyword] = useState('');

  useEffect(() => {
    if (!open) return;
    const close = (e: MouseEvent) => { if (!root.current?.contains(e.target as Node)) setOpen(false); };
    const esc = (e: KeyboardEvent) => { if (e.key === 'Escape') setOpen(false); };
    document.addEventListener('mousedown', close);
    document.addEventListener('keydown', esc);
    return () => { document.removeEventListener('mousedown', close); document.removeEventListener('keydown', esc); };
  }, [open]);

  const selected = options.find((o) => o.value === value);
  const term = keyword.trim().toLowerCase();
  const shown = options.filter((o) => !term || o.label.toLowerCase().includes(term));

  return (
    <div className="field picker" ref={root}>
      <label className="field__label" htmlFor={id}>{label}{required && <span className="field__required">*</span>}</label>
      <button id={id} type="button" className={error ? 'picker__trigger picker__trigger--error' : 'picker__trigger'} disabled={disabled}
        aria-expanded={open} aria-haspopup="listbox" aria-invalid={error ? true : undefined} onClick={() => setOpen(!open)}>
        <Icon name="building" />
        <span className={selected ? 'picker__value' : 'picker__value picker__value--empty'}>{selected ? selected.label : placeholder}</span>
        {selected?.badge && <StatusBadge label={selected.badge.label} tone={selected.badge.tone} />}
        <Icon name="chevron" />
      </button>
      {error && <p className="field__error">{error}</p>}
      {open && (
        <div className="picker__popover" role="listbox">
          <label className="picker__search">
            <Icon name="search" />
            <input autoFocus placeholder={searchPlaceholder} value={keyword} onChange={(e) => setKeyword(e.target.value)} />
          </label>
          <ul>
            {shown.map((o) => (
              <li key={o.value} role="option" aria-selected={o.value === value}>
                <button type="button" className={o.value === value ? 'is-selected' : undefined}
                  onClick={() => { onChange(o.value); setOpen(false); setKeyword(''); }}>
                  <span><strong>{o.label}</strong>{o.sub && <small>{o.sub}</small>}</span>
                  {o.badge && <StatusBadge label={o.badge.label} tone={o.badge.tone} />}
                </button>
              </li>
            ))}
            {shown.length === 0 && <li className="price-empty picker__none">Không có kết quả phù hợp.</li>}
          </ul>
          {footer && <p className="picker__footer">{footer}</p>}
        </div>
      )}
    </div>
  );
}
