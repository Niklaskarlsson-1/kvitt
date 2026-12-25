export function ErrorNote({ error }: { error: Error | null }) {
  return error && <p className="error-note" role="alert">{error.message}</p>;
}
