import {useCallback, useEffect, useState} from 'react';
import {downloaded} from './visits.js';

/** How often the installer was downloaded, or null while unknown, and what to call after a click on the button. */
export default function useDownloads() {
  const [downloads, setDownloads] = useState(null);
  const load = useCallback(() => fetch('/api/downloads')
    .then(r => r.ok ? r.json() : Promise.reject())
    .then(d => setDownloads(d.downloads))
    .catch(() => {}), []); // the button works without a number
  useEffect(() => { load(); }, [load]);
  const clicked = useCallback(() => { downloaded(); setTimeout(load, 1200); }, [load]); // by then the server has counted this one
  return [downloads, clicked];
}
