/* Sayfa içinde bir bölüme götürür: ekran yumuşakça kayar, odak da oraya geçer. */
export function goTo(element) {
    if (!element?.isConnected) {
        return;
    }

    const calm = matchMedia('(prefers-reduced-motion: reduce)').matches;
    element.scrollIntoView({ behavior: calm ? 'auto' : 'smooth', block: 'start' });
    element.focus({ preventScroll: true });
}
