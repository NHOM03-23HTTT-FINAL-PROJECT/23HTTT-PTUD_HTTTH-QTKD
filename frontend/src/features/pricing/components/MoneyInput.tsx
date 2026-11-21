import { digitsOnly, groupDigits, moneyWords } from '../utils/money';

type Props = { value: string; onChange: (digits: string) => void; label: string; invalid?: boolean };

/** Ô nhập đơn giá: hiển thị có dấu chấm ngăn cách hàng nghìn, kèm dòng đọc số ("34 triệu đồng") bên dưới. */
export function MoneyInput({ value, onChange, label, invalid }: Props) {
  const words = moneyWords(value);
  return (
    <div className="money-input">
      <div className={invalid ? 'money-input__box money-input__box--error' : 'money-input__box'}>
        <input inputMode="numeric" autoComplete="off" aria-label={label} placeholder="0" value={groupDigits(value)}
          onChange={(e) => onChange(digitsOnly(e.target.value))} />
      </div>
      {words && <small className="money-input__words">{words}</small>}
    </div>
  );
}
