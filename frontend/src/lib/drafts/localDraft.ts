const PREFIX = 'qtkd.draft.';

/** Bản nháp tạm trong trình duyệt: chỉ dùng khi chưa đẩy được lên máy chủ. */
export type LocalDraft<T> = { savedAt: string; values: T; baseVersion?: number };

export const localDraftKey = (userId: string, formKey: string) => `${PREFIX}${userId}.${formKey}`;

export function readLocalDraft<T>(key: string): LocalDraft<T> | null {
  try {
    const raw = localStorage.getItem(key);
    return raw ? (JSON.parse(raw) as LocalDraft<T>) : null;
  } catch {
    return null;
  }
}

export function writeLocalDraft<T>(key: string, draft: LocalDraft<T>) {
  try {
    localStorage.setItem(key, JSON.stringify(draft));
  } catch {
    // Không ghi được bộ nhớ trình duyệt thì vẫn còn bản trên máy chủ.
  }
}

/** Xóa bản tạm, trừ khi nó được ghi sau thời điểm `before` (người dùng đã nhập tiếp). */
export function clearLocalDraft(key: string, before = Number.POSITIVE_INFINITY) {
  try {
    const draft = readLocalDraft(key);
    if (draft && Date.parse(draft.savedAt) <= before) localStorage.removeItem(key);
  } catch {
    // Bỏ qua như trên.
  }
}

/** Đăng xuất xóa mọi bản tạm; đăng nhập bằng tài khoản khác xóa bản tạm của tài khoản cũ. */
export function clearLocalDrafts(exceptUserId?: string) {
  try {
    const keep = exceptUserId ? `${PREFIX}${exceptUserId}.` : null;
    Object.keys(localStorage)
      .filter((key) => key.startsWith(PREFIX) && (!keep || !key.startsWith(keep)))
      .forEach((key) => localStorage.removeItem(key));
  } catch {
    // Bỏ qua như trên.
  }
}
