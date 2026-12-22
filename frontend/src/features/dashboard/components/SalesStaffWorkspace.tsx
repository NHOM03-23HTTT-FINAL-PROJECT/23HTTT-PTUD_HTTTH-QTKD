import type { CurrentUser } from '@/app/providers/AuthProvider';
import { Link } from 'react-router-dom';
import { Icon } from '@/components/icon/Icon';
import { ROUTES } from '@/constants/routes';
import { formatDate } from '@/utils/format';
import { salesDashboardApi } from '../api/salesDashboardApi';
import type { WorkTask } from '../types/workQueue';
import { SuspendedAreasCard } from './SuspendedAreasCard';
import { actionPath, DashboardRecordQueue, WorkspaceNotices, useWorkspaceData } from './WorkQueue';
import './SalesOverview.css';

const categories = [
  { key: 'Contract', label: 'Hợp đồng', color: '#152238' },
  { key: 'Appendix', label: 'Phụ lục', color: '#a98a5b' },
  { key: 'PriceList', label: 'Bảng giá', color: '#cfc4ae' },
] as const;
const priceQueue = ROUTES.priceLists + '?trang-thai=cho-toi-xu-ly';
const priceReview = ROUTES.priceLists + '?trang-thai=' + encodeURIComponent('Chờ duyệt');

function Distribution({ counts }: { counts: number[] }) {
  const total = counts.reduce((sum, count) => sum + count, 0);
  let offset = 0;
  return <>
    <svg className="sales-overview__donut" viewBox="0 0 120 120" role="img" aria-label={'Hồ sơ cần xử lý: ' + total}>
      <circle cx="60" cy="60" r="46" fill="none" stroke="#dfdcd6" strokeWidth="14" />
      {categories.map((category, index) => {
        const length = total ? counts[index] * 100 / total : 0;
        const start = offset;
        offset += length;
        return length > 0 && <circle key={category.key} cx="60" cy="60" r="46" fill="none" stroke={category.color}
          strokeWidth="14" pathLength="100" strokeDasharray={Math.max(0.5, length - (length === 100 ? 0 : 0.7)) + ' 100'}
          strokeDashoffset={-start} transform="rotate(-90 60 60)" />;
      })}
      <text x="60" y="59" textAnchor="middle" className="sales-overview__total">{total}</text>
      <text x="60" y="76" textAnchor="middle" className="sales-overview__caption">Hồ sơ</text>
    </svg>
    <ul className="sales-overview__legend">{categories.map((category, index) => <li key={category.key}>
      <span style={{ background: category.color }} /><span>{category.label}</span><strong>{counts[index]}</strong>
    </li>)}</ul>
  </>;
}

function QueueTrend({ tasks, asOf }: { tasks: WorkTask[]; asOf: string }) {
  const days = Array.from({ length: 7 }, (_, index) => formatDate(Date.parse(asOf) - (6 - index) * 86400000));
  const counts = days.map(day => tasks.filter(task => task.since && formatDate(task.since) === day).length);
  const max = Math.max(4, ...counts);
  const points = counts.map((value, index) => [28 + index * 42, 106 - value / max * 84]);
  return <svg className="sales-overview__chart" viewBox="0 0 306 134" role="img"
    aria-label={days.map((day, index) => day + ': ' + counts[index]).join(', ')}>
    {[0, 1, 2, 3, 4].map(tick => <line key={tick} x1="24" x2="286" y1={22 + tick * 21} y2={22 + tick * 21} stroke="#dfdcd6" strokeDasharray="3 4" />)}
    <polyline points={points.map(point => point.join(',')).join(' ')} fill="none" stroke="#152238" strokeWidth="2" />
    {points.map(([x, y], index) => <g key={days[index]}>
      <circle cx={x} cy={y} r="3" fill="#152238"><title>{days[index]} · {counts[index]} hồ sơ</title></circle>
      <text x={x} y="125" textAnchor="middle">{days[index].slice(0, 5)}</text>
    </g>)}
  </svg>;
}

function ContractBars({ tasks, waiting }: { tasks: WorkTask[]; waiting: { recordType: string; kind: string }[] }) {
  const groups = [
    { label: 'Dự thảo', rows: tasks.filter(task => task.kind === 'Draft') },
    { label: 'Cần sửa', rows: tasks.filter(task => task.kind === 'Revision') },
    { label: 'Đang duyệt', rows: waiting.filter(row => row.kind === 'Review') },
  ].map(group => ({ label: group.label, counts: categories.slice(0, 2).map(category => group.rows.filter(row => row.recordType === category.key).length) }));
  const max = Math.max(4, ...groups.flatMap(group => group.counts));
  return <>
    <svg className="sales-overview__chart" viewBox="0 0 306 134" role="img" aria-label={groups.map(group => group.label + ': ' + group.counts.join(' / ')).join(', ')}>
      {[0, 1, 2, 3, 4].map(tick => <line key={tick} x1="20" x2="286" y1={22 + tick * 21} y2={22 + tick * 21} stroke="#dfdcd6" strokeDasharray="3 4" />)}
      {groups.map((group, index) => <g key={group.label}>
        {group.counts.map((count, series) => {
          const x = 42 + index * 90 + series * 24;
          const height = 84 * count / max;
          return <g key={series}><rect x={x} y={106 - height} width="18" height={height} rx="2" fill={categories[series].color} />
            <text x={x + 9} y={100 - height} textAnchor="middle">{count}</text></g>;
        })}
        <text x={63 + index * 90} y="125" textAnchor="middle">{group.label}</text>
      </g>)}
    </svg>
    <div className="sales-overview__series">{categories.slice(0, 2).map(category => <span key={category.key}><i style={{ background: category.color }} />{category.label}</span>)}</div>
  </>;
}

export function SalesStaffWorkspace({ user, forbidden }: { user: CurrentUser; forbidden?: string }) {
  const { state, reload } = useWorkspaceData(user, salesDashboardApi.get);
  const data = state.kind === 'ready' ? state.data : null;
  const urgent = data?.tasks.filter(task => task.priority === 1) ?? [];
  const counts = categories.map(category => new Set(data?.tasks.filter(task => task.recordType === category.key).map(task => task.code)).size);
  const reviewCount = data?.waiting.filter(row => row.kind === 'Review' && row.recordType === 'PriceList').length ?? 0;
  const stats = data ? [
    { label: 'Hồ sơ cần xử lý', value: counts.reduce((sum, count) => sum + count, 0), hint: counts[0] + ' hợp đồng, ' + counts[1] + ' phụ lục, ' + counts[2] + ' bảng giá', icon: 'list' },
    { label: 'Việc ưu tiên', value: urgent.length, hint: 'Cần chú ý thời hạn', icon: 'alert', tone: 'danger' },
    { label: 'Đang phê duyệt', value: data.counts.inReview + reviewCount, hint: data.counts.inReview + ' HĐ/PL, ' + reviewCount + ' bảng giá', icon: 'workflow' },
    { label: 'HĐ sắp hết hạn', value: data.counts.expiring, hint: 'Trong 30 ngày tới', icon: 'clock', tone: 'warning' },
  ] as const : [];

  return <div className="sales-overview">
    <header className="page-header">
      <div className="page-header__title"><h1>Tổng quan kinh doanh</h1>
        {data && <p>{new Intl.DateTimeFormat('vi-VN', { dateStyle: 'full', timeZone: 'Asia/Ho_Chi_Minh' }).format(new Date(data.generatedAt))}</p>}
      </div>
    </header>
    <WorkspaceNotices forbidden={forbidden} state={state} onRetry={reload} />
    {data && <>
      <div className="sales-overview__stats">{stats.map(stat => <section className="sales-overview__panel" key={stat.label}>
        <div className="sales-overview__heading"><span>{stat.label}</span><Icon name={stat.icon} size={16} /></div>
        <strong className="sales-overview__value" data-tone={'tone' in stat ? stat.tone : undefined}>{stat.value}</strong><p>{stat.hint}</p>
      </section>)}</div>
      <div className="sales-overview__upper">
        <section className="sales-overview__panel">
          <h2><Icon name="alert" size={16} /> Việc cần ưu tiên ({urgent.length})</h2>
          {urgent.length ? <div className="sales-overview__table"><table>
            <thead><tr><th>Hồ sơ</th><th>Việc cần làm</th><th>Thời hạn</th></tr></thead>
            <tbody>{urgent.map((task, index) => {
              const path = task.primaryAction && actionPath(task.primaryAction, task);
              const due = task.dueInDays;
              return <tr key={task.code + ':' + task.kind + ':' + index}>
                <td>{path ? <Link to={path}>{task.code}</Link> : <strong>{task.code}</strong>}<small>{task.subject}</small></td>
                <td>{task.task}</td><td data-tone={due !== null && due <= 0 ? 'danger' : 'warning'}>
                  {due === null ? '—' : due < 0 ? 'Quá hạn ' + -due + ' ngày' : due === 0 ? 'Hôm nay' : 'Còn ' + due + ' ngày'}
                </td>
              </tr>;
            })}</tbody>
          </table></div> : <p>Không có việc ưu tiên.</p>}
        </section>
        <section className="sales-overview__panel"><h2>Phân bổ hồ sơ cần xử lý</h2><Distribution counts={counts} /></section>
      </div>
      <div className="sales-overview__charts">
        <section className="sales-overview__panel"><div className="sales-overview__heading"><h2>Việc đang chờ theo ngày phát sinh</h2><span>7 ngày</span></div>
          <QueueTrend tasks={data.tasks} asOf={data.generatedAt} /></section>
        <section className="sales-overview__panel"><h2>Hợp đồng và phụ lục</h2><ContractBars tasks={data.tasks} waiting={data.waiting} /></section>
        <section className="sales-overview__panel sales-overview__prices"><h2>Bảng giá</h2>
          <Link to={priceQueue}><span>Cần xử lý</span><strong>{data.counts.priceTasks}</strong></Link>
          <Link to={priceReview}><span>Đang duyệt</span><strong>{reviewCount}</strong></Link>
          {user.permissions.has('contracts.create') && <Link to={ROUTES.priceListCreate}>Lập bảng giá</Link>}
        </section>
      </div>
    </>}
    {/* Ngoài khối chờ dữ liệu để tải song song với số liệu kinh doanh. */}
    <SuspendedAreasCard user={user} compact />
    {data && <DashboardRecordQueue tasks={data.tasks} waiting={data.waiting} />}
  </div>;
}
