import { useEffect, type RefObject } from 'react';

export function useContractStepScroll(formRef: RefObject<HTMLElement>) {
  useEffect(() => {
    const form = formRef.current;
    if (!form) return;
    let viewport = form.parentElement;
    while (viewport && !/^(auto|scroll|overlay)$/.test(getComputedStyle(viewport).overflowY)) {
      viewport = viewport.parentElement;
    }
    const scrollTarget = viewport ?? window;
    let frame = 0;
    let active: HTMLElement | undefined;

    function update() {
      frame = 0;
      const top = viewport?.getBoundingClientRect().top ?? 0;
      const height = viewport?.clientHeight ?? window.innerHeight;
      const sections = Array.from(form!.querySelectorAll<HTMLElement>('.contract-section--step'));
      const visible = sections.filter(section => {
        const box = section.getBoundingClientRect();
        return box.bottom > top && box.top < top + height;
      });
      const scroller = viewport ?? document.scrollingElement;
      const atEnd = scroller && scroller.scrollHeight > scroller.clientHeight &&
        scroller.scrollHeight - scroller.clientHeight - scroller.scrollTop <= 2;
      const next = atEnd ? visible.at(-1)
        : visible.filter(section => section.getBoundingClientRect().top <= top + height * 0.25).at(-1) ?? visible[0];
      if (next === active) return;
      active?.removeAttribute('data-step-in-view');
      next?.setAttribute('data-step-in-view', '');
      active = next;
    }

    function schedule() {
      if (!frame) frame = requestAnimationFrame(update);
    }

    const resize = new ResizeObserver(schedule);
    form.setAttribute('data-track-steps', '');
    resize.observe(form);
    scrollTarget.addEventListener('scroll', schedule, { passive: true });
    window.addEventListener('resize', schedule);
    schedule();
    return () => {
      resize.disconnect();
      scrollTarget.removeEventListener('scroll', schedule);
      window.removeEventListener('resize', schedule);
      cancelAnimationFrame(frame);
      active?.removeAttribute('data-step-in-view');
      form.removeAttribute('data-track-steps');
    };
  }, [formRef]);
}
