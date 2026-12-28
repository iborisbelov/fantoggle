import {useCallback, useRef} from 'react';
import gsap from 'gsap';
import {useGSAP} from '@gsap/react';
import {ScrollTrigger} from 'gsap/ScrollTrigger';
import {ScrollSmoother} from 'gsap/ScrollSmoother';

gsap.registerPlugin(useGSAP, ScrollTrigger, ScrollSmoother);

/** All movement of the page. People who ask their system for less motion get a still page. */
export default function useMotion(root) {
  const base = useRef(1); // speed of the logo at rest

  useGSAP(() => {
    const media = gsap.matchMedia();
    media.add({motion: '(prefers-reduced-motion: no-preference)', wide: '(min-width: 861px)'}, ({conditions: {motion, wide}}) => {
      if (!motion) return;
      const page = ScrollSmoother.create({wrapper: '#smooth-wrapper', content: '#smooth-content', smooth: 1.2});

      // The logo always turns: faster while the page moves and when the fans in the window speed up.
      const logo = gsap.to('.logo svg', {rotation: 360, duration: 4, ease: 'none', repeat: -1});
      const turn = () => {
        const wanted = base.current + Math.min(Math.abs(page.getVelocity()) / 130, 9);
        logo.timeScale(gsap.utils.interpolate(logo.timeScale(), wanted, 0.12));
      };
      gsap.ticker.add(turn);
      if (!root.current.querySelector('.hero')) {
        gsap.from('header, .paper > *', {y: 30, opacity: 0, duration: 0.7, ease: 'power3.out', stagger: {amount: 0.5}});
        return () => gsap.ticker.remove(turn);
      }

      gsap.utils.toArray('.trio svg').forEach((fan, i) => gsap.to(fan, {rotation: 360, duration: [7, 3.5, 1.4][i], ease: 'none', repeat: -1}));

      // First screen
      gsap.timeline({defaults: {ease: 'power3.out', duration: 0.9}})
        .from('header', {y: -30, opacity: 0, duration: 0.6})
        .from('h1 span', {y: 70, opacity: 0, stagger: 0.12}, 0.1)
        .from('h1 i', {scale: 0, rotation: -140, stagger: 0.12, ease: 'back.out(1.8)'}, 0.45)
        .from('.hero > p, .hero .btns, .hero small', {y: 30, opacity: 0, stagger: 0.1}, 0.6)
        .from('.stage', {y: 90, opacity: 0}, 0.8)
        .from('.stage > div', {y: 110, opacity: 0, stagger: 0.1}, 0.95);

      // The windows open like a fan. The first screen moves their frames, the scroll moves the pictures inside.
      if (wide) {
        const open = {trigger: '.stage', start: 'top 92%', end: 'center 52%', scrub: 1};
        gsap.from('.stage > div:nth-child(1) img', {xPercent: 72, rotation: -9, scale: 0.9, ease: 'none', scrollTrigger: open});
        gsap.from('.stage > div:nth-child(3) img', {xPercent: -72, rotation: 9, scale: 0.9, ease: 'none', scrollTrigger: {...open}});
      }

      gsap.from('.more h2', {y: 60, opacity: 0, duration: 0.9, ease: 'power3.out', scrollTrigger: {trigger: '.more h2', start: 'top 88%'}});
      gsap.set('.card', {y: 70, opacity: 0});
      ScrollTrigger.batch('.card', {start: 'top 90%', once: true, onEnter: cards => gsap.to(cards, {y: 0, opacity: 1, duration: 0.9, ease: 'power3.out', stagger: 0.12})});
      gsap.from('.langs img', {y: 170, rotation: 0, stagger: 0.15, ease: 'none', scrollTrigger: {trigger: '.langs', start: 'top 85%', end: 'bottom 75%', scrub: 1}});
      gsap.from('#top-speed', {textContent: 3100, duration: 1.8, ease: 'power2.out', snap: {textContent: 100}, scrollTrigger: {trigger: '#top-speed', start: 'top 88%'}});

      gsap.from('.get', {y: 90, scale: 0.92, ease: 'none', scrollTrigger: {trigger: '.get', start: 'top 100%', end: 'top 55%', scrub: 1}});
      gsap.from('.get h2, .get .btns, .get li', {y: 40, opacity: 0, duration: 0.8, ease: 'power3.out', stagger: 0.1, scrollTrigger: {trigger: '.get', start: 'top 70%'}});

      return () => gsap.ticker.remove(turn);
    });
  }, {scope: root});

  /** Tells the logo how fast the fans in the window are. */
  return useCallback(rpm => { base.current = (rpm / 3100) ** 2; }, []);
}
