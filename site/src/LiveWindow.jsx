import {useEffect, useState} from 'react';
import Icon from './Icon.jsx';
import {EMAIL} from './Frame.jsx';

// The same controls and fan speeds as in the program; temperature and load are samples.
const MODES = {Eco: {steps: 5, heat: 58, load: 12}, Balanced: {steps: 5, heat: 66, load: 23}, Performance: {steps: 3, heat: 74, load: 41}};
const FANS = ['Auto', 'Max', 'Manual'];

function speeds({mode, fan, step}) {
  if (fan === 'Max') return [5900, 5700];
  if (fan === 'Auto') return [3100, 2600];
  const share = step / (MODES[mode].steps - 1);
  return [3100 + 2800 * share, 2600 + 3100 * share].map(x => Math.round(x / 100) * 100);
}

export default function LiveWindow({onSpeed}) {
  const [state, setState] = useState({mode: 'Balanced', fan: 'Auto', step: 2});
  const {steps, heat, load} = MODES[state.mode];
  const manual = state.fan === 'Manual';
  const [cpu, gpu] = speeds(state);
  useEffect(() => onSpeed(cpu), [cpu, onSpeed]);

  const setMode = mode => setState(s => ({...s, mode, step: Math.round(s.step / (MODES[s.mode].steps - 1) * (MODES[mode].steps - 1))}));

  return (
    <div className="win" role="group" aria-label="FanToggle window">
      <div className="modes">
        {Object.keys(MODES).map(m => (
          <button key={m} className={m === state.mode ? 'on' : ''} aria-pressed={m === state.mode} onClick={() => setMode(m)}><i><Icon name={m}/></i>{m}</button>
        ))}
      </div>
      <hr/>
      <div className="fans">
        {FANS.map(f => (
          <button key={f} className={f === state.fan ? 'on' : ''} aria-pressed={f === state.fan} onClick={() => setState(s => ({...s, fan: f}))}>{f}</button>
        ))}
      </div>
      <div className={manual ? '' : 'idle'}>
        <div className="steps" style={{'--p': manual ? state.step / (steps - 1) : 0}}>
          {Array.from({length: steps}, (_, i) => (
            <button key={i} aria-label={`Manual, step ${i + 1} of ${steps}`} className={!manual || i > state.step ? '' : i === state.step ? 'on' : 'past'}
              onClick={() => setState(s => ({...s, fan: 'Manual', step: i}))}/>
          ))}
        </div>
        <div className="ends"><span>quiet</span><span>loud</span></div>
      </div>
      <hr/>
      <table><tbody>
        <tr><td>CPU</td><td>{heat} °C</td><td>{load} %</td><td>{cpu} rpm</td></tr>
        <tr><td>GPU</td><td>{heat - 12} °C</td><td>{load - 8} %</td><td>{gpu} rpm</td></tr>
      </tbody></table>
      <hr/>
      <div className="links"><a href="/">fantoggle.com</a><a href={`mailto:${EMAIL}`}>Contact</a></div>
    </div>
  );
}
