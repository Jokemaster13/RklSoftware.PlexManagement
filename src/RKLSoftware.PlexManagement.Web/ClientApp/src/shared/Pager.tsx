export function Pager({
  start,
  count,
  total,
  pageSize,
  onChange,
  suffix
}: {
  start: number;
  count: number;
  total: number;
  pageSize: number;
  onChange: (start: number) => void;
  suffix?: string;
}) {
  const from = total === 0 || count === 0 ? 0 : start + 1;
  const to = start + count;
  return (
    <div className="d-flex flex-wrap align-items-center gap-3 mt-3">
      <div className="btn-group" role="group" aria-label="Pagination">
        <button
          type="button"
          className="btn btn-outline-secondary"
          disabled={start === 0}
          onClick={() => onChange(Math.max(0, start - pageSize))}
        >
          Previous
        </button>
        <button
          type="button"
          className="btn btn-outline-secondary"
          disabled={start + count >= total}
          onClick={() => onChange(start + pageSize)}
        >
          Next
        </button>
      </div>
      <span className="text-body-secondary">
        {from === 0 ? '0 of 0' : `${from}–${to} of ${total}`}
        {suffix}
      </span>
    </div>
  );
}
