// Google Analytics and Meta Pixel. Neither is loaded, and no cookie is set, before the visitor agrees.
const ANALYTICS = 'G-QWT4DK0JHP';
const PIXEL = '2386178635503054';
const KEY = 'visits'; // yes, no, or nothing while the visitor has not chosen
export const ASK = 'ask-about-visits';

let running = false;

/** 'yes', 'no' or null. A browser that asks not to be tracked has already answered. */
export function choice() {
  if (navigator.globalPrivacyControl) return 'no';
  try { return localStorage.getItem(KEY); } catch { return 'no'; } // nowhere to remember the answer: do not ask on every page
}

export function choose(yes) {
  try { localStorage.setItem(KEY, yes ? 'yes' : 'no'); } catch { /* the choice holds for this page */ }
  if (yes) return start();
  forget();
  if (running) location.reload(); // the only way to stop scripts that already run
}

/** On every page: counts the visit of those who agreed. */
export function begin() {
  if (choice() === 'yes') start();
  else forget(); // the scripts may have put a cookie back while the page was closing
}

function forget() {
  for (const name of document.cookie.split(/; */).map(c => c.split('=')[0]).filter(n => /^_(ga|gid|gat|fbp|fbc)/.test(n)))
    for (const domain of ['', `;domain=.${location.hostname}`]) document.cookie = `${name}=;max-age=0;path=/${domain}`;
}

function load(src) {
  const script = document.createElement('script');
  script.async = true;
  script.src = src;
  document.head.append(script);
}

function start() {
  if (running) return;
  running = true;
  window.dataLayer = window.dataLayer || [];
  window.gtag = function () { window.dataLayer.push(arguments); };
  window.gtag('js', new Date());
  window.gtag('config', ANALYTICS);
  load(`https://www.googletagmanager.com/gtag/js?id=${ANALYTICS}`);
  const fbq = window.fbq = function () { fbq.callMethod ? fbq.callMethod(...arguments) : fbq.queue.push(arguments); };
  window._fbq = fbq;
  Object.assign(fbq, {push: fbq, loaded: true, version: '2.0', queue: []});
  fbq('set', 'autoConfig', false, PIXEL); // or Meta would also note every click on a button
  fbq('init', PIXEL);
  fbq('track', 'PageView');
  load('https://connect.facebook.net/en_US/fbevents.js');
}

/** The one thing worth knowing besides visits: did they take the program? */
export function downloaded() {
  if (!running) return;
  window.gtag('event', 'download');
  window.fbq('trackCustom', 'Download');
}
