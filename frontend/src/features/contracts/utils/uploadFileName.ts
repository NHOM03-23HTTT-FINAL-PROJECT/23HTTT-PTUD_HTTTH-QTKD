const MAX_FILE_NAME = 255;
const FORBIDDEN = /[\\/:*?"<>|\u0000-\u001f]/;

export function splitFileName(name: string) {
  const dot = name.lastIndexOf('.');
  return dot > 0 ? { base: name.slice(0, dot), ext: name.slice(dot) } : { base: name, ext: '' };
}

/** Trả về thông báo lỗi, hoặc null khi tên hợp lệ. */
export function validateBaseName(base: string, ext: string, taken: string[]) {
  const name = base.trim();
  if (!name) return 'Nhập tên tệp.';
  if (FORBIDDEN.test(name)) return 'Tên tệp không được chứa ký tự \\ / : * ? " < > |';
  if (name.length + ext.length > MAX_FILE_NAME) return `Tên tệp quá dài (tối đa ${MAX_FILE_NAME} ký tự gồm phần mở rộng).`;
  if (taken.includes(name + ext)) return 'Tên này đã có trong danh sách tệp.';
  return null;
}

export function renamedFile(file: File, base: string) {
  const { ext } = splitFileName(file.name);
  const name = base.trim() + ext;
  return name === file.name ? file : new File([file], name, { type: file.type, lastModified: file.lastModified });
}
