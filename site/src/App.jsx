import {useRef} from 'react';
import Frame from './Frame.jsx';
import Icon from './Icon.jsx';
import LiveWindow from './LiveWindow.jsx';
import useDownloads from './useDownloads.js';
import useMotion from './useMotion.js';
import useStars from './useStars.js';
import useViews from './useViews.js';

const REPO = 'iborisbelov/fantoggle';
const GITHUB = `https://github.com/${REPO}`;

const short = n => n > 999 ? `${(n / 1000).toFixed(1)}K` : n;

function Download({look, downloads, onClick, children}) {
  return (
    <a className={`btn ${look}`} href="/download" onClick={onClick}>
      <Icon name="down"/>{children}
      {downloads !== null && <span className="stars" title={`Downloaded ${downloads} times`}>{short(downloads)}</span>}
    </a>
  );
}

function GitHub({look, stars}) {
  return (
    <a className={`btn ${look}`} href={GITHUB} aria-label="GitHub">
      <Icon name="github"/><span className="word">GitHub</span>
      {stars !== null && <span className="stars" title="Stars on GitHub"><Icon name="star"/>{short(stars)}</span>}
    </a>
  );
}

/** How often the page was opened. Looks like the button next to it, but is only a number. */
function Views({views}) {
  return views !== null && <span className="btn gray views" role="img" aria-label={`Page views: ${views}`} title="Page views"><Icon name="eye"/>{short(views)}</span>;
}

function Shot({name, alt, lazy}) {
  return <img src={`/img/${name}.png`} width="696" height="732" alt={alt} loading={lazy ? 'lazy' : undefined}/>;
}

const Tile = ({mode, look}) => <i className={look}><Icon name={mode}/></i>;

export default function App() {
  const root = useRef(null);
  const stars = useStars(REPO);
  const [downloads, clicked] = useDownloads();
  const views = useViews();
  const setSpeed = useMotion(root);

  return (
    <Frame root={root} corner={<div className="btns"><Views views={views}/><GitHub look="gray" stars={stars}/></div>}>
      <section className="hero">
        <h1><span>Quiet <Tile mode="Eco" look="eco"/>,</span> <span>steady <Tile mode="Balanced" look="bal"/></span> <span>or full power <Tile mode="Performance" look="perf"/></span></h1>
        <p>FanToggle switches the power mode and fans of your OMEN laptop from an icon next to the clock. No waiting for Omen Gaming Hub to open.</p>
        <div className="btns"><Download look="black" downloads={downloads} onClick={clicked}>Download for Windows</Download><GitHub look="gray" stars={stars}/></div>
        <small>Free, under 1&nbsp;MB. For now, only for the OMEN&nbsp;15&#8209;ek0xxx.</small>
      </section>

      <div className="stage">
        <div><Shot name="eco" alt="FanToggle window in Eco mode"/></div>
        <div><Shot name="light" alt="FanToggle window in Balanced mode with the fans set by hand"/></div>
        <div><Shot name="dark" alt="FanToggle window in the dark theme, Performance mode"/></div>
      </div>

      <section className="more">
        <h2>Everything in one small window</h2>
        <div className="grid">
          <div className="card half live"><LiveWindow onSpeed={setSpeed}/><p>Go ahead, click it. The numbers are sample readings.</p></div>
          <div className="card half langs">
            <h3>38 languages, light and dark</h3><p>It follows your Windows, nothing to set up.</p>
            <Shot name="ja" alt="FanToggle in Japanese" lazy/><Shot name="de" alt="FanToggle in German, dark theme" lazy/>
          </div>
          <div className="card third">
            <div className="trio"><Icon name="fan" className="eco"/><Icon name="fan" className="bal"/><Icon name="fan" className="perf"/></div>
            <h3>The icon tells the mode</h3><p>Green for Eco, blue for Balanced, red for Performance.</p>
          </div>
          <div className="card third">
            <span className="num"><span id="top-speed">5900</span> rpm</span>
            <h3>when you want it</h3><p>Up from 3100 in light use. Let the laptop decide, go full speed or set the fans by hand.</p>
          </div>
          <div className="card third">
            <span className="num">CPU + GPU</span>
            <h3>at a glance</h3><p>Temperature, load and fan speed, right in the window.</p>
          </div>
        </div>
      </section>

      <section className="get" id="install">
        <div>
          <h2>Installed in a minute</h2>
          <div className="btns"><Download look="white" downloads={downloads} onClick={clicked}>Download</Download><GitHub look="dim" stars={stars}/></div>
        </div>
        <ol>
          <li><b>Open FanToggleSetup.exe</b><span>If Windows warns about an unknown publisher, click More info, then Run anyway.</span></li>
          <li><b>Click Install</b><span>Administrator rights are needed once.</span></li>
          <li><b>Find the fan next to the clock</b><span>FanToggle checks the model first and will not install on an unsupported laptop.</span></li>
        </ol>
      </section>
    </Frame>
  );
}
