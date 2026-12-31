import {useEffect, useState} from 'react';
import {ASK, choice, choose} from './visits.js';

/** Asks once, and again from the Legal page. */
export default function Consent() {
  const [open, setOpen] = useState(() => choice() === null);
  useEffect(() => {
    const ask = () => setOpen(true);
    addEventListener(ASK, ask);
    return () => removeEventListener(ASK, ask);
  }, []);
  if (!open) return null;
  const answer = yes => { setOpen(false); choose(yes); };
  return (
    <section className="ask" aria-label="Visit statistics">
      <p><b>May Google and Meta count your visit?</b> Google Analytics and Meta Pixel use cookies to show us how people find this site. Neither loads unless you agree. <a href="/legal/">Details</a></p>
      <div><button className="btn gray" onClick={() => answer(false)}>No, thanks</button><button className="btn black" onClick={() => answer(true)}>Yes, count me</button></div>
    </section>
  );
}
