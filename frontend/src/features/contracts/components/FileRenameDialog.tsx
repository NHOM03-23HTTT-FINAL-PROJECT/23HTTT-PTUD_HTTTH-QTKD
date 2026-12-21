import { useEffect, useId, useRef, useState, type FormEvent } from 'react';
import { Button } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { InputField } from '@/components/form/InputField';
import { renamedFile, splitFileName, validateBaseName } from '../utils/uploadFileName';

type FileRenameDialogProps = {
  files: File[];
  existingNames: string[];
  onConfirm: (files: File[]) => void;
  onCancel: () => void;
};

export function FileRenameDialog({ files, existingNames, onConfirm, onCancel }: FileRenameDialogProps) {
  const formId = useId();
  const firstRef = useRef<HTMLInputElement>(null);
  const [bases, setBases] = useState(() => files.map((file) => splitFileName(file.name).base));
  const [submitted, setSubmitted] = useState(false);

  useEffect(() => {
    firstRef.current?.focus();
    firstRef.current?.select();
  }, []);

  const fullNames = bases.map((base, index) => base.trim() + splitFileName(files[index].name).ext);
  const errors = bases.map((base, index) => validateBaseName(
    base,
    splitFileName(files[index].name).ext,
    [...existingNames, ...fullNames.filter((_, other) => other !== index)],
  ));

  function submit(event: FormEvent) {
    // Hộp thoại nằm trong form hồ sơ theo cây React, không để sự kiện gửi đi tiếp.
    event.preventDefault();
    event.stopPropagation();
    setSubmitted(true);
    if (errors.some(Boolean)) return;
    onConfirm(files.map((file, index) => renamedFile(file, bases[index])));
  }

  return (
    <Dialog
      title="Đặt tên tệp"
      description={files.length === 1 ? `Tên gốc: ${files[0].name}` : `${files.length} tệp đã chọn.`}
      role="dialog"
      icon="file"
      tone="info"
      initialFocus="first"
      width={520}
      onClose={onCancel}
      actions={
        <>
          <Button variant="secondary" onClick={onCancel}>Hủy</Button>
          <Button type="submit" form={formId}>Thêm tệp</Button>
        </>
      }
    >
      <form id={formId} className="contract-dialog-form" onSubmit={submit} noValidate>
        {files.map((file, index) => (
          <InputField
            key={index}
            ref={index === 0 ? firstRef : undefined}
            label={files.length === 1 ? 'Tên tệp' : `Tên tệp ${index + 1}`}
            required
            value={bases[index]}
            error={submitted ? errors[index] ?? undefined : undefined}
            hint="Phần mở rộng của tệp được giữ nguyên."
            trailing={<span className="file-rename__ext">{splitFileName(file.name).ext}</span>}
            onChange={(event) => setBases((current) => current.map((base, i) => (i === index ? event.target.value : base)))}
          />
        ))}
      </form>
    </Dialog>
  );
}
