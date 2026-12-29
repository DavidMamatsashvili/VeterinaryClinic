/** A status shown as a coloured pill; the colour repeats what the text already says. */
function StatusBadge({ status }: { status: string }) {
  return (
    <span className="badge" data-status={status}>
      {status}
    </span>
  )
}

export default StatusBadge
