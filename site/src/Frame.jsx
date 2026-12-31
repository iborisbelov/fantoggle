import Consent from './Consent.jsx';
import Icon from './Icon.jsx';

export const EMAIL = 'iborisbelov@gmail.com';

/** What every page shares: the scrolling frame, the turning logo and the footer. */
export default function Frame({root, corner, children}) {
  return (<>
    <div id="smooth-wrapper" ref={root}><div id="smooth-content"><div className="wrap">
      <header>
        <a className="logo" href="/"><Icon name="fan"/>FanToggle</a>
        {corner}
      </header>
      <main>{children}</main>
      <footer>
        <p>© 2026 FanToggle. Unofficial, not affiliated with HP. Fan speeds were measured on an OMEN 15-ek0xxx.</p>
        <nav aria-label="Footer"><a href="/legal/">Legal</a><a href="/terms/">Terms</a><a href={`mailto:${EMAIL}`}>Contact</a></nav>
      </footer>
    </div></div></div>
    <Consent/>
  </>);
}
