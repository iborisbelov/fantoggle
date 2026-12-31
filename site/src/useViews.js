import {useEffect, useState} from 'react';

let counted; // one opened page is one view, however often React runs the effect

/** Counts this view and gives how often the page was opened, or null while unknown. */
export default function useViews() {
  const [views, setViews] = useState(null);
  useEffect(() => {
    counted ??= fetch('/api/views', {method: 'POST'}).then(r => r.ok ? r.json() : Promise.reject());
    counted.then(d => setViews(d.views)).catch(() => {}); // the page is fine without a number
  }, []);
  return views;
}
