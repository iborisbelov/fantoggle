let counted = false; // one opened page is one view, however often React runs the effect

/** Tells the server that the page was opened. The total is not shown on the site. */
export default function countView() {
  if (counted) return;
  counted = true;
  fetch('/api/views', {method: 'POST'}).catch(() => {}); // the page is fine without it
}
