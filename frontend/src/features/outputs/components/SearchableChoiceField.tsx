import { useEffect, useId, useRef, useState, type KeyboardEvent } from 'react';
import '@/components/form/InputField.css';
import '@/components/form/SelectField.css';
import { Icon } from '@/components/icon/Icon';
import { normalizeSearchText } from '@/features/customers/utils/customerSearch';
import type { Choice } from '../types/output';
import './SearchableChoiceField.css';

type Props = {
  label: string;
  placeholder: string;
  choices: (Choice & { detail?: string })[];
  value: string;
  disabled: boolean;
  onChange: (id: string) => void;
};

export function SearchableChoiceField({ label, placeholder, choices, value, disabled, onChange }: Props) {
  const id = useId();
  const input = useRef<HTMLInputElement>(null);
  const list = useRef<HTMLUListElement>(null);
  const [open, setOpen] = useState(false);
  const [query, setQuery] = useState<string | null>(null);
  const [active, setActive] = useState(-1);
  const selected = choices.find(item => item.id === value);
  const term = normalizeSearchText(query ?? '');
  const visible = term ? choices.filter(item =>
    normalizeSearchText(item.label).includes(term) || (item.detail && normalizeSearchText(item.detail).includes(term))
  ) : choices;

  useEffect(() => {
    // Chỉ ID đã chọn mới hợp lệ, kể cả khi người dùng đã gõ đủ tên.
    input.current?.setCustomValidity(selected ? '' : `Vui lòng chọn ${label.toLowerCase()} trong danh sách.`);
  }, [selected?.id, label]);
  useEffect(() => {
    // Gõ tiếp sau Enter hoặc Escape sẽ tìm lại từ đầu, không nối vào tên đã chọn.
    if (!open && document.activeElement === input.current) input.current?.select();
  }, [open]);
  useEffect(() => {
    if (open && active >= 0) list.current?.children[active]?.scrollIntoView({ block: 'nearest' });
  }, [open, active]);

  function close() {
    setOpen(false);
    setQuery(null);
    setActive(-1);
  }
  function choose(next: string) {
    if (next !== value) onChange(next);
    close();
  }
  function handleKey(event: KeyboardEvent<HTMLInputElement>) {
    if (event.nativeEvent.isComposing) return;
    if (event.key === 'Enter') {
      event.preventDefault();
      if (!open) setOpen(true);
      else if (visible[active]) choose(visible[active].id);
    } else if (event.key === 'Escape') {
      if (open) {
        event.preventDefault();
        event.stopPropagation();
      }
      close();
    } else if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      setOpen(true);
      if (visible.length) setActive(event.key === 'ArrowDown'
        ? Math.min(active + 1, visible.length - 1)
        : active < 0 ? visible.length - 1 : Math.max(active - 1, 0));
    }
  }

  return <div className="field out-choice">
    <label className="field__label" htmlFor={id}>{label}<span aria-hidden="true" className="field__required">*</span></label>
    <div className={`field__box select-box${disabled ? ' field__box--disabled' : ''}`}>
      <input ref={input} id={id} className="field__input" role="combobox" autoComplete="off" required disabled={disabled}
        aria-expanded={open} aria-autocomplete="list" aria-controls={open ? id + '-list' : undefined}
        aria-activedescendant={open && visible[active] ? id + '-' + active : undefined}
        placeholder={placeholder} value={query ?? selected?.label ?? ''}
        onFocus={event => { event.target.select(); setOpen(true); }}
        onClick={event => { if (query === null) event.currentTarget.select(); setOpen(true); }}
        onBlur={close} onKeyDown={handleKey}
        onChange={event => { setQuery(event.target.value); setOpen(true); setActive(0); }} />
      {value && <button type="button" className="out-choice__clear" aria-label={`Xóa lựa chọn ${label.toLowerCase()}`}
        disabled={disabled} onClick={() => choose('')}><Icon name="x" size={16} /></button>}
      <Icon name="chevron" className="select-box__chevron" />
      {open && <ul ref={list} id={id + '-list'} role="listbox" aria-label={label} className="out-choice__list"
        onMouseDown={event => event.preventDefault()}>
        {visible.map((item, index) => <li key={item.id} role="option" id={id + '-' + index}
          aria-selected={item.id === value} className={active === index ? 'is-active' : undefined}
          onClick={() => choose(item.id)}>
          {item.label}{item.detail && <small>{item.detail}</small>}
        </li>)}
        {!visible.length && <li role="presentation"><span role="status">Không tìm thấy kết quả.</span></li>}
      </ul>}
    </div>
  </div>;
}
