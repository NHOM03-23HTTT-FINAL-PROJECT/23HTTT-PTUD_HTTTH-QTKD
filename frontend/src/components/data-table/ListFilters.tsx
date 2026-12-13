import { useState, type FormEventHandler, type ReactNode } from 'react';
import { Button } from '@/components/button/Button';
import { Icon } from '@/components/icon/Icon';
import './ListFilters.css';

export function ListFilters({ search, onSearch, children, disabled, showSearchLabel }: {
  search: ReactNode; onSearch?: FormEventHandler; children?: ReactNode; disabled?: boolean; showSearchLabel?: boolean;
}) {
  return <form className="list-filters" role="search" onSubmit={onSearch ?? (event => event.preventDefault())} onScroll={event => {
    event.currentTarget.querySelectorAll<HTMLDetailsElement>("details[open]").forEach(filter => { filter.open = false; });
  }}>
    <div className="list-filters__search-row">{search}</div>
    {children && <div className="list-filters__options">{children}</div>}
    {onSearch && <Button className={showSearchLabel ? undefined : 'btn--icon'} variant={showSearchLabel ? 'primary' : 'ghost'}
      type="submit" disabled={disabled} aria-label="Tìm kiếm" title="Tìm kiếm">
      <Icon name="search" size={16} />{showSearchLabel && 'Tìm kiếm'}
    </Button>}
  </form>;
}

type Option = { value: string; label: string; searchText?: string };

function FilterDisclosure({ summary, accessibleLabel, children, onClose }: {
  summary: ReactNode; accessibleLabel?: string; children: ReactNode; onClose?: () => void;
}) {
  return <details className="list-filter" onToggle={event => {
    const details = event.currentTarget;
    if (!details.open) return onClose?.();
    const box = details.getBoundingClientRect();
    const panel = details.querySelector<HTMLElement>(".list-filter__choices");
    if (!panel) return;
    panel.style.left = Math.max(8, Math.min(box.left, window.innerWidth - panel.offsetWidth - 8)) + "px";
    panel.style.top = (box.bottom + panel.offsetHeight + 8 > window.innerHeight
      ? Math.max(8, box.top - panel.offsetHeight - 4) : box.bottom + 4) + "px";
  }} onBlur={event => {
    if (!event.currentTarget.contains(event.relatedTarget)) event.currentTarget.open = false;
  }} onKeyDown={event => {
    if (event.key !== 'Escape' || !event.currentTarget.open) return;
    event.stopPropagation();
    event.currentTarget.open = false;
    event.currentTarget.querySelector('summary')?.focus();
  }}>
    <summary aria-label={accessibleLabel}>{summary} <Icon name="chevron" size={14} /></summary>
    <div className="list-filter__choices">{children}</div>
  </details>;
}

export function SingleChoiceFilter<Value extends string>({ label, options, value, onChange }: {
  label: string; options: { value: Value; label: string }[]; value: Value; onChange: (value: Value) => void;
}) {
  const selectedLabel = options.find(option => option.value === value)?.label ?? label;
  return <FilterDisclosure summary={selectedLabel} accessibleLabel={`${label}: ${selectedLabel}`}>
    {options.map(option => <button key={option.value} type="button" className="list-filter__option"
      aria-pressed={option.value === value} onClick={event => {
        const disclosure = event.currentTarget.closest('details');
        if (disclosure) {
          disclosure.open = false;
          disclosure.querySelector('summary')?.focus();
        }
        onChange(option.value);
      }}>
      {option.label}{option.value === value && <Icon name="check" size={14} />}
    </button>)}
  </FilterDisclosure>;
}

export function CheckboxFilter({ label, options, value, onChange, searchPlaceholder }: {
  label: string; options: Option[]; value: string[]; onChange: (values: string[]) => void; searchPlaceholder?: string;
}) {
  const [search, setSearch] = useState('');
  const term = search.trim().toLocaleLowerCase('vi');
  const visible = term ? options.filter(option => (option.searchText ?? option.label).toLocaleLowerCase('vi').includes(term)) : options;
  return <FilterDisclosure summary={value.length ? `${label} (${value.length})` : label} onClose={() => setSearch('')}>
      {searchPlaceholder && <input type="search" placeholder={searchPlaceholder} aria-label={searchPlaceholder}
        value={search} onChange={event => setSearch(event.target.value)}
        onKeyDown={event => { if (event.key === 'Enter') event.preventDefault(); }} />}
      <label><input type="checkbox" checked={value.length === 0} onChange={() => onChange([])} />Tất cả</label>
      {searchPlaceholder && !visible.length && <p>Không tìm thấy kết quả.</p>}
      {visible.map(option => <label key={option.value}>
        <input type="checkbox" checked={value.includes(option.value)} onChange={event => onChange(event.target.checked
          ? [...value, option.value] : value.filter(item => item !== option.value))} />{option.label}
      </label>)}
  </FilterDisclosure>;
}
