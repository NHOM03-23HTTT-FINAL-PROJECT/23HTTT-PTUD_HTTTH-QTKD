import { useEffect, useMemo, useRef, useState, type FocusEvent, type FormEvent } from 'react';
import { Button } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { useToast } from '@/components/feedback/Toast';
import { InputField } from '@/components/form/InputField';
import { SelectField } from '@/components/form/SelectField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { ROLES } from '@/constants/roles';
import { PasswordPolicy } from '@/features/auth/components/PasswordRules';
import { meetsPolicy } from '@/features/auth/utils/passwordPolicy';
import { adminDashboardApi, type AdminDepartment, type AdminUser } from '@/features/dashboard/api/adminDashboardApi';
import { focusFirstError, leftField, useTouched } from '@/hooks/useTouched';
import { EMAIL_MESSAGE, isEmail } from '@/utils/contactRules';
import { formatDateTime } from '@/utils/format';
import { ApiError } from '@/lib/http/client';
import { usersApi, type UserStatusChange } from '../api/usersApi';
import { USER_STATUS_BADGE, departmentName, roleName } from '../utils/userPresentation';

const ERRORS: Record<string, string> = {
  DUPLICATE_USERNAME: 'Tên đăng nhập đã được dùng, kể cả bởi tài khoản đã vô hiệu hóa. Nếu nhân sự đã có tài khoản bị vô hiệu hóa, hãy kích hoạt lại tài khoản đó.',
  DUPLICATE_EMAIL: 'Email đã được dùng, kể cả bởi tài khoản đã vô hiệu hóa. Nếu nhân sự đã có tài khoản bị vô hiệu hóa, hãy kích hoạt lại tài khoản đó.',
  INVALID_ROLE_DEPARTMENT: 'Vai trò không thuộc phòng ban đã chọn.',
  WEAK_PASSWORD: 'Mật khẩu tạm chưa đáp ứng chính sách mật khẩu.',
  REASON_REQUIRED: 'Nhập lý do.',
  SELF_SUSPEND: 'Không thể vô hiệu hóa tài khoản đang đăng nhập.',
  ALREADY_SUSPENDED: 'Tài khoản đã bị vô hiệu hóa trước đó. Danh sách đã được tải lại.',
  LAST_ADMIN: 'Đây là tài khoản Quản trị hệ thống đang hoạt động cuối cùng nên không thể vô hiệu hóa.',
  NOT_SUSPENDED: 'Tài khoản không còn ở trạng thái vô hiệu hóa. Danh sách đã được tải lại.',
  IDEMPOTENCY_CONFLICT: 'Yêu cầu tạo tài khoản trước đó có dữ liệu khác. Đóng hộp thoại và thử lại.',
  VALIDATION: 'Dữ liệu chưa hợp lệ. Kiểm tra lại các trường.',
};
const STALE = new Set(['ALREADY_SUSPENDED', 'NOT_SUSPENDED']);
const message = (error: unknown) => error instanceof ApiError ? ERRORS[error.code] ?? 'Không lưu được. Vui lòng thử lại.' : 'Không lưu được. Vui lòng thử lại.';
const newKey = () => (typeof crypto.randomUUID === 'function' ? crypto.randomUUID() : `${Date.now()}-${Math.random()}`);

function useDepartments() {
  const [departments, setDepartments] = useState<AdminDepartment[] | null>(null);
  const [failed, setFailed] = useState(false);
  const [attempt, setAttempt] = useState(0);
  useEffect(() => {
    const controller = new AbortController();
    setFailed(false);
    adminDashboardApi.departments(controller.signal).then(setDepartments, () => { if (!controller.signal.aborted) setFailed(true); });
    return () => controller.abort();
  }, [attempt]);
  return { departments, failed, retry: () => setAttempt((n) => n + 1) };
}

function LoadError({ text, onRetry }: { text: string; onRetry: () => void }) {
  return (
    <div className="user-dialog__load-error" role="alert">
      <p className="field__error">{text}</p>
      <Button variant="secondary" onClick={onRetry}>Thử lại</Button>
    </div>
  );
}

function DepartmentRoleFields({ departments, departmentId, role, errors, onChange, onLeave }: {
  departments: AdminDepartment[]; departmentId: string; role: string; errors: { department?: string; role?: string };
  onChange: (departmentId: string, role: string) => void;
  onLeave: (field: 'departmentId' | 'role') => void;
}) {
  const code = departments.find((item) => item.departmentId === departmentId)?.code;
  const roles = Object.values(ROLES).filter((item) => item.department === code);
  const noRoles = Boolean(code) && roles.length === 0;
  return (
    <>
      <SelectField label="Phòng ban" required placeholder="Chọn phòng ban" value={departmentId} error={errors.department}
        options={departments.map((item) => ({ value: item.departmentId, label: departmentName(item.code) }))}
        onChange={(value) => onChange(value, '')} onBlur={(event) => { if (leftField(event)) onLeave('departmentId'); }} />
      <SelectField label="Vai trò" required placeholder={code ? 'Chọn vai trò' : 'Chọn phòng ban trước'} value={role} error={errors.role ?? (noRoles ? 'Phòng ban này chưa có vai trò để gán. Chọn phòng ban khác.' : undefined)}
        disabled={!code || noRoles} options={roles.map((item) => ({ value: item.code, label: item.name }))}
        onChange={(value) => onChange(departmentId, value)} onBlur={(event) => { if (leftField(event)) onLeave('role'); }} />
    </>
  );
}

type Form = { username: string; email: string; fullName: string; departmentId: string; role: string; password: string };
const EMPTY: Form = { username: '', email: '', fullName: '', departmentId: '', role: '', password: '' };

function validate(form: Form): Partial<Record<keyof Form, string>> {
  const errors: Partial<Record<keyof Form, string>> = {};
  if (!/^[a-z0-9._-]{1,100}$/.test(form.username.trim().toLowerCase())) errors.username = 'Chỉ dùng chữ thường không dấu, số và . _ -';
  if (!isEmail(form.email.trim())) errors.email = EMAIL_MESSAGE;
  if (!form.fullName.trim()) errors.fullName = 'Nhập họ tên.';
  if (!form.departmentId) errors.departmentId = 'Chọn phòng ban.';
  if (!form.role) errors.role = 'Chọn vai trò.';
  if (!meetsPolicy(form.password)) errors.password = 'Mật khẩu tạm chưa đáp ứng chính sách.';
  return errors;
}

export function CreateUserDialog({ onClose, onCreated }: { onClose: () => void; onCreated: () => void }) {
  const { departments, failed, retry } = useDepartments();
  const { showToast } = useToast();
  const [form, setForm] = useState<Form>(EMPTY);
  const [attempted, setAttempted] = useState(false);
  const { touched, touch } = useTouched<keyof Form>();
  // Lỗi do máy chủ trả về cho một ô, hết hiệu lực khi ô đó được sửa.
  const [serverErrors, setServerErrors] = useState<Partial<Record<keyof Form, string>>>({});
  const found = validate(form);
  const errorOf = (field: keyof Form) => ((attempted || touched.has(field)) && found[field]) || serverErrors[field];
  const [formError, setFormError] = useState('');
  const [saving, setSaving] = useState(false);
  const [confirmLeave, setConfirmLeave] = useState(false);
  const key = useMemo(newKey, []);
  const latest = useRef(form);
  latest.current = form;
  const dirty = Object.entries(form).some(([field, value]) => value !== EMPTY[field as keyof Form]);
  const set = (patch: Partial<Form>) => {
    setForm((current) => ({ ...current, ...patch }));
    setServerErrors((current) => Object.fromEntries(Object.entries(current).filter(([field]) => !(field in patch))));
  };
  const leave = (field: keyof Form) => (event: FocusEvent) => { if (leftField(event)) touch(field); };
  // Cảnh báo trùng trước khi lưu; kiểm tra lỗi thì bỏ qua vì lúc lưu máy chủ vẫn kiểm tra lại.
  async function checkTaken(field: 'username' | 'email') {
    const value = form[field].trim();
    if (!value || validate(form)[field]) return;
    try {
      const taken = await usersApi.availability({ [field]: value });
      const error = field === 'username' ? taken.usernameTaken && ERRORS.DUPLICATE_USERNAME : taken.emailTaken && ERRORS.DUPLICATE_EMAIL;
      if (error && latest.current[field].trim() === value) setServerErrors((current) => ({ ...current, [field]: error }));
    } catch { /* Lúc lưu vẫn kiểm tra lại. */ }
  }
  const close = () => (dirty && !saving ? setConfirmLeave(true) : onClose());

  async function submit(event?: FormEvent) {
    event?.preventDefault();
    setAttempted(true); setServerErrors({}); setFormError('');
    if (Object.keys(found).length > 0) { focusFirstError(); return; }
    setSaving(true);
    try {
      const user = await usersApi.create({ ...form, username: form.username.trim().toLowerCase(), email: form.email.trim().toLowerCase(), fullName: form.fullName.trim() }, key);
      showToast({ title: 'Đã tạo tài khoản', description: `${user.fullName} (${user.username}) cần đổi mật khẩu ở lần đăng nhập đầu.` });
      onCreated();
    } catch (error) {
      const code = error instanceof ApiError ? error.code : '';
      if (code === 'DUPLICATE_USERNAME') setServerErrors({ username: ERRORS.DUPLICATE_USERNAME });
      else if (code === 'DUPLICATE_EMAIL') setServerErrors({ email: ERRORS.DUPLICATE_EMAIL });
      else if (code === 'INVALID_ROLE_DEPARTMENT') setServerErrors({ role: ERRORS.INVALID_ROLE_DEPARTMENT });
      else if (code === 'WEAK_PASSWORD') setServerErrors({ password: ERRORS.WEAK_PASSWORD });
      else setFormError(message(error));
    } finally {
      setSaving(false);
    }
  }

  if (confirmLeave) {
    return (
      <Dialog title="Bỏ thông tin đang nhập?" tone="warning" icon="alert" initialFocus="first" onClose={() => setConfirmLeave(false)}
        actions={<><Button variant="secondary" onClick={() => setConfirmLeave(false)}>Tiếp tục nhập</Button><Button variant="danger" onClick={onClose}>Bỏ thay đổi</Button></>}>
        <p>Thông tin tài khoản chưa được lưu sẽ bị mất.</p>
      </Dialog>
    );
  }

  return (
    <Dialog title="Tạo tài khoản" description="Mỗi tài khoản có đúng một vai trò thuộc phòng ban đã chọn." tone="info" icon="user-plus" width={600}
      onClose={close}
      actions={<><Button variant="secondary" onClick={close} disabled={saving}>Hủy</Button><Button onClick={() => void submit()} disabled={saving || !departments}>{saving ? 'Đang lưu…' : 'Tạo tài khoản'}</Button></>}>
      {failed ? <LoadError text="Không tải được danh sách phòng ban và vai trò." onRetry={retry} /> : (
      <form className="user-dialog__form" onSubmit={(event) => void submit(event)} noValidate>
        <InputField label="Họ tên" required value={form.fullName} error={errorOf('fullName')} maxLength={200} onBlur={leave('fullName')} onChange={(event) => set({ fullName: event.target.value })} />
        <InputField label="Tên đăng nhập" required value={form.username} error={errorOf('username')} maxLength={100} onBlur={(event) => { if (leftField(event)) { touch('username'); void checkTaken('username'); } }} autoComplete="off" onChange={(event) => set({ username: event.target.value })} />
        <InputField label="Email công ty" required type="email" value={form.email} error={errorOf('email')} maxLength={254} onBlur={(event) => { if (leftField(event)) { touch('email'); void checkTaken('email'); } }} autoComplete="off" onChange={(event) => set({ email: event.target.value })} />
        {departments && <DepartmentRoleFields departments={departments} departmentId={form.departmentId} role={form.role}
          errors={{ department: errorOf('departmentId'), role: errorOf('role') }} onChange={(departmentId, role) => set({ departmentId, role })} onLeave={touch} />}
        <InputField label="Mật khẩu tạm" required type="password" value={form.password} error={errorOf('password')} onBlur={leave('password')} autoComplete="new-password"
          hint="Người dùng phải đổi mật khẩu ở lần đăng nhập đầu." onChange={(event) => set({ password: event.target.value })} />
        <PasswordPolicy password={form.password} />
        {formError && <p className="field__error" role="alert">{formError}</p>}
      </form>
      )}
    </Dialog>
  );
}

function AccountSummary({ user }: { user: AdminUser }) {
  return (
    <dl className="user-dialog__summary">
      <div><dt>Họ tên</dt><dd>{user.fullName}</dd></div>
      <div><dt>Tên đăng nhập</dt><dd>{user.username}</dd></div>
      <div><dt>Email</dt><dd>{user.email}</dd></div>
      <div><dt>Phòng ban</dt><dd>{departmentName(user.department)}</dd></div>
      <div><dt>Vai trò</dt><dd>{roleName(user.roles[0])}</dd></div>
      <div><dt>Trạng thái</dt><dd>{USER_STATUS_BADGE[user.status]?.label ?? user.status}</dd></div>
    </dl>
  );
}

export function SuspendUserDialog({ user, onClose, onDone }: { user: AdminUser; onClose: () => void; onDone: () => void }) {
  const { showToast } = useToast();
  const [reason, setReason] = useState('');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);

  async function submit() {
    if (!reason.trim()) { setError(ERRORS.REASON_REQUIRED); focusFirstError(); return; }
    setSaving(true); setError('');
    try {
      await usersApi.suspend(user.id, reason.trim());
      showToast({ title: 'Đã vô hiệu hóa tài khoản', description: `${user.fullName} đã bị đăng xuất khỏi mọi phiên.` });
      onDone();
    } catch (failure) {
      if (failure instanceof ApiError && STALE.has(failure.code)) {
        showToast({ title: 'Không vô hiệu hóa được tài khoản', description: message(failure) });
        onDone();
      } else setError(message(failure));
    } finally {
      setSaving(false);
    }
  }

  return (
    <Dialog title="Vô hiệu hóa tài khoản" tone="danger" icon="lock" width={520} initialFocus="first" onClose={onClose}
      actions={<><Button variant="secondary" onClick={onClose} disabled={saving}>Hủy</Button><Button variant="danger" onClick={() => void submit()} disabled={saving}>{saving ? 'Đang lưu…' : 'Vô hiệu hóa'}</Button></>}>
      <AccountSummary user={user} />
      <p className="user-dialog__warning">Người dùng bị đăng xuất ngay khỏi mọi thiết bị và không thể đăng nhập cho đến khi được kích hoạt lại. Lịch sử thao tác vẫn được giữ. Hồ sơ đang giao cho người dùng không tự chuyển cho người khác.</p>
      <TextAreaField label="Lý do" required value={reason} error={error} maxLength={1000} onChange={(event) => { setReason(event.target.value); setError(''); }}
        onBlur={(event) => { if (leftField(event) && !reason.trim()) setError(ERRORS.REASON_REQUIRED); }} />
    </Dialog>
  );
}

const HISTORY_LABEL: Record<string, string> = { USER_CREATED: 'Tạo tài khoản', USER_SUSPENDED: 'Vô hiệu hóa', USER_REACTIVATED: 'Kích hoạt lại' };

export function ReactivateUserDialog({ user, onClose, onDone }: { user: AdminUser; onClose: () => void; onDone: () => void }) {
  const { departments, failed, retry } = useDepartments();
  const { showToast } = useToast();
  const [history, setHistory] = useState<UserStatusChange[] | null>(null);
  const [historyFailed, setHistoryFailed] = useState(false);
  const [historyAttempt, setHistoryAttempt] = useState(0);
  const [departmentId, setDepartmentId] = useState('');
  const [role, setRole] = useState(user.roles[0] ?? '');
  const [reason, setReason] = useState('');
  const [errors, setErrors] = useState<{ department?: string; role?: string; reason?: string; form?: string }>({});
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    setHistoryFailed(false);
    usersApi.statusHistory(user.id, controller.signal).then(setHistory, () => { if (!controller.signal.aborted) setHistoryFailed(true); });
    return () => controller.abort();
  }, [user.id, historyAttempt]);
  useEffect(() => {
    if (departments && !departmentId) setDepartmentId(departments.find((item) => item.code === user.department)?.departmentId ?? '');
  }, [departments, departmentId, user.department]);

  const lastSuspension = history?.find((item) => item.action === 'USER_SUSPENDED');

  async function submit() {
    const found = { department: departmentId ? undefined : 'Chọn phòng ban.', role: role ? undefined : 'Chọn vai trò.', reason: reason.trim() ? undefined : ERRORS.REASON_REQUIRED };
    setErrors(found);
    if (found.department || found.role || found.reason) { focusFirstError(); return; }
    setSaving(true);
    try {
      await usersApi.reactivate(user.id, { reason: reason.trim(), departmentId, role });
      showToast({ title: 'Đã kích hoạt lại tài khoản', description: `${user.fullName} đăng nhập được bằng mật khẩu hiện có.` });
      onDone();
    } catch (failure) {
      const code = failure instanceof ApiError ? failure.code : '';
      if (code === 'INVALID_ROLE_DEPARTMENT') setErrors({ role: ERRORS.INVALID_ROLE_DEPARTMENT });
      else if (STALE.has(code)) {
        showToast({ title: 'Không kích hoạt lại được tài khoản', description: message(failure) });
        onDone();
      } else setErrors({ form: message(failure) });
    } finally {
      setSaving(false);
    }
  }

  return (
    <Dialog title="Kích hoạt lại tài khoản" tone="info" icon="refresh" width={600} initialFocus="first" onClose={onClose}
      actions={<><Button variant="secondary" onClick={onClose} disabled={saving}>Hủy</Button><Button onClick={() => void submit()} disabled={saving || !departments || !history}>{saving ? 'Đang lưu…' : 'Kích hoạt lại'}</Button></>}>
      <AccountSummary user={user} />
      {historyFailed
        ? <LoadError text="Không tải được lý do vô hiệu hóa và lịch sử trạng thái." onRetry={() => setHistoryAttempt((n) => n + 1)} />
        : <p className="user-dialog__note"><strong>Lý do vô hiệu hóa gần nhất:</strong> {history === null ? 'Đang tải…' : lastSuspension?.reason ?? 'Không có ghi nhận.'}</p>}
      {history && history.length > 0 && (
        <ol className="user-dialog__history" aria-label="Lịch sử trạng thái">
          {history.map((item) => (
            <li key={`${item.action}-${item.at}`}>
              <span>{formatDateTime(item.at)}</span>
              <strong>{HISTORY_LABEL[item.action] ?? item.action}</strong>
              <span>{item.actorName ?? '—'}{item.reason ? ` · ${item.reason}` : ''}</span>
            </li>
          ))}
        </ol>
      )}
      {failed && <LoadError text="Không tải được danh sách phòng ban và vai trò." onRetry={retry} />}
      {departments && <DepartmentRoleFields departments={departments} departmentId={departmentId} role={role} errors={errors}
        onChange={(nextDepartment, nextRole) => { setDepartmentId(nextDepartment); setRole(nextRole); setErrors((current) => ({ ...current, department: undefined, role: undefined })); }}
        onLeave={(field) => setErrors((current) => (field === 'departmentId'
          ? { ...current, department: departmentId ? undefined : 'Chọn phòng ban.' }
          : { ...current, role: role ? current.role : 'Chọn vai trò.' }))} />}
      <TextAreaField label="Lý do kích hoạt lại" required value={reason} error={errors.reason} maxLength={1000} onChange={(event) => { setReason(event.target.value); setErrors((current) => ({ ...current, reason: undefined })); }}
        onBlur={(event) => { if (leftField(event) && !reason.trim()) setErrors((current) => ({ ...current, reason: ERRORS.REASON_REQUIRED })); }} />
      {errors.form && <p className="field__error" role="alert">{errors.form}</p>}
    </Dialog>
  );
}
