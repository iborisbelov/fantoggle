import {StrictMode} from 'react';
import {createRoot} from 'react-dom/client';
import '@fontsource-variable/onest/wght.css';
import './style.css';
import App from './App.jsx';
import {Legal, Terms} from './Papers.jsx';
import {begin} from './visits.js';

begin();

const Page = {legal: Legal, terms: Terms}[document.body.dataset.page] ?? App;
createRoot(document.getElementById('root')).render(<StrictMode><Page/></StrictMode>);
