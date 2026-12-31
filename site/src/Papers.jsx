import {useRef} from 'react';
import Frame, {EMAIL} from './Frame.jsx';
import useMotion from './useMotion.js';
import {ASK} from './visits.js';

const Mail = () => <a href={`mailto:${EMAIL}`}>{EMAIL}</a>;

function Paper({title, updated = 'December 28, 2026', children}) {
  const root = useRef(null);
  useMotion(root);
  return <Frame root={root}><article className="paper"><h1>{title}</h1><p className="date">Last updated: {updated}</p>{children}</article></Frame>;
}

export function Legal() {
  return (
    <Paper title="Legal notice and privacy" updated="December 30, 2026">
      <h2>About</h2>
      <p>FanToggle is an independent project. It is not made, endorsed or supported by HP. Questions, requests and reports go to <Mail/>.</p>
      <h2>Trademarks</h2>
      <p>HP and OMEN are trademarks of HP Inc. Windows is a trademark of Microsoft. NVIDIA is a trademark of NVIDIA Corporation. They are named here only to say what FanToggle works with.</p>
      <h2>Copyright</h2>
      <p>The name FanToggle, the program, this site and its pictures are © 2026 FanToggle.</p>
      <h2>What this site collects</h2>
      <ul>
        <li><b>Downloads and page views.</b> We keep two numbers: how many times the installer was downloaded and how many times the main page was opened. They are totals, with no cookies and nothing about who came.</li>
        <li><b>Server log.</b> Like most web servers, ours writes down the address, time, page and browser of each request, to keep the site running and safe. These logs are deleted after about two weeks.</li>
        <li><b>GitHub stars.</b> Your browser asks GitHub for the number of stars, so GitHub sees that request.</li>
        <li><b>Nothing else, unless you agree.</b> There are no accounts and no ads on this site.</li>
      </ul>
      <h2>Visit statistics, only if you agree</h2>
      <p>On your first visit we ask whether Google Analytics and Meta Pixel may count it. If you say no, or your browser sends the Global Privacy Control signal, none of this is loaded. If you say yes:</p>
      <ul>
        <li><b>Google Analytics</b> tells us how many people come, from which sites and countries, which pages they open and whether they download the program. Google receives your address, browser and device type, and sets cookies whose names begin with _ga.</li>
        <li><b>Meta Pixel</b> tells us the same about people who come from Facebook and Instagram. Meta receives your address, browser and the pages you open here, sets the cookie _fbp, may connect the visit to your Meta account, and may use it to choose ads.</li>
      </ul>
      <p>Google and Meta may keep this data in other countries, under their own rules: <a href="https://policies.google.com/privacy">Google</a>, <a href="https://www.facebook.com/privacy/policy/">Meta</a>.</p>
      <p><button className="btn gray" onClick={() => dispatchEvent(new Event(ASK))}>Change my choice</button></p>
      <h2>What the program collects</h2>
      <p>Nothing. FanToggle does not connect to the internet. Your last choice is stored in the Windows registry, and a small log stays in the program's folder on your laptop.</p>
      <h2>Your data</h2>
      <p>To ask what the server log holds about your address, or to have it removed, write to <Mail/>.</p>
    </Paper>
  );
}

export function Terms() {
  return (
    <Paper title="Terms of use">
      <h2>In short</h2>
      <p>FanToggle is free. Use it on the supported laptop, at your own risk. By downloading or installing it you agree to these terms.</p>
      <h2>What you may do</h2>
      <p>You may download, install and use FanToggle free of charge, at home and at work. Please share this site rather than your own copy of the file, so that people get the current version. The source code can be read on GitHub.</p>
      <h2>Supported laptop</h2>
      <p>FanToggle is made for the OMEN 15-ek0xxx with board 878A. The installer checks this. Do not change the program or the installer to get around that check: other models use other BIOS commands, and the wrong ones can do harm.</p>
      <h2>What it changes</h2>
      <p>FanToggle sends power mode and fan commands to the BIOS of your laptop, may change the Turbo Boost setting of your power plan and the refresh rate of the built-in screen, and can switch off the automatic start of Omen Gaming Hub if you agree to it during setup. Uninstalling brings these settings back.</p>
      <h2>No warranty</h2>
      <p>FanToggle is provided as is, without any warranty. Setting the fans by hand affects how warm your laptop gets. As far as the law allows, we are not liable for damage, lost data or lost profits that come from using FanToggle or from not being able to use it. Rights that the law gives you and that cannot be excluded stay untouched.</p>
      <h2>Changes</h2>
      <p>We may update the program, this site and these terms. The date at the top shows the current version.</p>
      <h2>Contact</h2>
      <p>Write to <Mail/>.</p>
    </Paper>
  );
}
