import { useState, type CSSProperties, type ReactNode } from 'react';
import { Icon } from '@/components/icon/Icon';
import { Pagination, LIST_PAGE_SIZE } from './Pagination';
import { isRowClick, openPrimaryRowLink } from './rowNavigation';
import './DataTable.css';

const FLEX_COLUMN_MIN = 160;

export type TableSort = { key: string; descending: boolean };

export type Column<Row> = {
  key: string;
  header: string;
  /** Độ rộng cố định (px); bỏ trống để cột co giãn lấp phần còn lại. */
  width?: number;
  align?: 'start' | 'end';
  render: (row: Row) => ReactNode;
};

export type DataTableProps<Row> = {
  columns: Column<Row>[];
  rows: Row[];
  rowKey: (row: Row) => string;
  emptyText?: string;
  /** Lớp thêm cho từng dòng, ví dụ tô nổi dòng bị ảnh hưởng. */
  rowClassName?: (row: Row) => string | undefined;
  onRowClick?: (row: Row) => void;
  openRowLink?: boolean;
  sort?: TableSort;
  onSort?: (sort: TableSort) => void;
  sortableKeys?: readonly string[];
  paginate?: boolean;
  paginationUnit?: string;
};

export function DataTable<Row>({ columns, rows, rowKey, emptyText = 'Chưa có dữ liệu.', rowClassName, onRowClick, openRowLink, sort, onSort, sortableKeys, paginate = true, paginationUnit = 'mục' }: DataTableProps<Row>) {
  const [requestedPage, setPage] = useState(1);
  const page = Math.min(requestedPage, Math.max(1, Math.ceil(rows.length / LIST_PAGE_SIZE)));
  const visibleRows = paginate ? rows.slice((page - 1) * LIST_PAGE_SIZE, page * LIST_PAGE_SIZE) : rows;
  // Giữ bề rộng tối thiểu cho cột co giãn; bảng cuộn ngang thay vì bóp cột.
  const rowMin = columns.some((column) => column.width) ? columns.reduce((sum, column) => sum + (column.width ?? FLEX_COLUMN_MIN), 0) : 0;
  return (
    <>
    <div className="data-table" role="table" style={{ '--row-min': `${rowMin}px` } as CSSProperties}>
      <div className="data-table__row data-table__row--head" role="row">
        {columns.map((column) => (
          <div key={column.key} role="columnheader" aria-sort={sort?.key === column.key ? sort.descending ? "descending" : "ascending" : undefined} className={cellClass(column)} style={cellStyle(column)}>
            {onSort && sortableKeys?.includes(column.key) ? (
              <button className="data-table__sort" type="button" onClick={() => {
                setPage(1);
                onSort({ key: column.key, descending: sort?.key === column.key && !sort.descending });
              }}>
                {column.header}<Icon name="chevron" size={14} className={sort?.key === column.key && !sort.descending ? "data-table__sort--ascending" : undefined} />
              </button>
            ) : column.header}
          </div>
        ))}
      </div>
      {rows.length === 0 ? (
        <p className="data-table__empty">{emptyText}</p>
      ) : (
        visibleRows.map((row) => (
          <div key={rowKey(row)} className={['data-table__row', (onRowClick || openRowLink) && 'data-table__row--clickable', rowClassName?.(row)].filter(Boolean).join(' ')} role="row"
            tabIndex={onRowClick && !openRowLink ? 0 : undefined}
            onKeyDown={onRowClick && !openRowLink ? event => {
              if (event.target === event.currentTarget && (event.key === 'Enter' || event.key === ' ')) {
                event.preventDefault();
                onRowClick(row);
              }
            } : undefined}
            onClick={(onRowClick || openRowLink) ? event => {
              if (onRowClick) {
                if (isRowClick(event)) onRowClick(row);
              } else openPrimaryRowLink(event);
            } : undefined}>
            {columns.map((column) => (
              <div key={column.key} role="cell" className={cellClass(column)} style={cellStyle(column)}>
                {column.render(row)}
              </div>
            ))}
          </div>
        ))
      )}
    </div>
    {paginate && rows.length > LIST_PAGE_SIZE && <Pagination page={page} size={LIST_PAGE_SIZE} total={rows.length}
      arrows unit={paginationUnit} onPageChange={setPage} />}
    </>
  );
}

type CellLayout = Pick<Column<never>, 'width' | 'align'>;

function cellClass(column: CellLayout) {
  return column.align === 'end' ? 'data-table__cell data-table__cell--end' : 'data-table__cell';
}

function cellStyle(column: CellLayout) {
  return column.width ? { width: column.width, flexShrink: 0 } : { flex: 1, minWidth: 0 };
}
