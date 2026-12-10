export const unlockFileAccept = '.pdf,.doc,.docx,.xls,.xlsx,.jpg,.jpeg,.png';
export type UnlockAttachment = { id: string; name: string; file?: File; error?: string };

export function unlockAttachment(file: File, id: string = crypto.randomUUID()): UnlockAttachment {
  const extension = file.name.slice(file.name.lastIndexOf('.')).toLowerCase();
  const error = !file.size ? 'Tệp rỗng. Chọn tệp có nội dung.'
    : file.size > 20 * 1024 * 1024 ? 'Tệp vượt quá 20 MB.'
      : !unlockFileAccept.split(',').includes(extension) ? 'Chỉ nhận PDF, Word, Excel, JPG hoặc PNG.'
        : file.name.length > 255 || /[\u0000-\u001f\u007f]/.test(file.name) ? 'Tên tệp không hợp lệ.' : undefined;
  return { id, name: file.name, file, error };
}

// A draft stores names only; a restored name never represents an uploaded file.
export function restoreUnlockAttachments(names: string[]): UnlockAttachment[] {
  return names.map(name => ({ id: crypto.randomUUID(), name }));
}
