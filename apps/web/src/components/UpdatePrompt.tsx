export function UpdatePrompt({ needRefresh, onUpdate, onLater }: { needRefresh: boolean; onUpdate: () => void; onLater: () => void }) {
  if (!needRefresh) return null
  return <div className="update-toast" role="status">
    <div><strong>Update ready</strong><span>A new version is available.</span></div>
    <button onClick={onUpdate}>Update now</button>
    <button className="quiet" onClick={onLater}>Later</button>
  </div>
}
