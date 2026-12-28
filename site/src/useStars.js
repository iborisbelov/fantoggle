import {useEffect, useState} from 'react';

/** Stars of the repository, or null while they are unknown. */
export default function useStars(repo) {
  const [stars, setStars] = useState(null);
  useEffect(() => {
    const stop = new AbortController();
    fetch(`https://api.github.com/repos/${repo}`, {signal: stop.signal})
      .then(r => r.ok ? r.json() : Promise.reject())
      .then(d => setStars(d.stargazers_count))
      .catch(() => {}); // the button works without a number
    return () => stop.abort();
  }, [repo]);
  return stars;
}
