/* Küçük etkileşimler. Olaylar belgeden dinlenir; böylece statik oturum sayfalarında da etkileşimli sayfalarda da çalışır. */
const calm = matchMedia('(prefers-reduced-motion: reduce)');
const mouse = matchMedia('(hover: hover) and (pointer: fine)');

const Rules = {
    length: value => value.length >= 8,
    upper: value => /[A-Z]/.test(value),
    lower: value => /[a-z]/.test(value),
    digit: value => /[0-9]/.test(value),
    symbol: value => /[^A-Za-z0-9]/.test(value)
};

function reveal(button, visible) {
    document.getElementById(button.dataset.reveal).type = visible ? 'text' : 'password';
    button.setAttribute('aria-pressed', visible);
}

document.addEventListener('click', event => {
    const eye = event.target.closest('[data-reveal]');
    if (eye) {
        reveal(eye, eye.getAttribute('aria-pressed') !== 'true');
    }
});

document.addEventListener('input', event => {
    const list = event.target.id && document.querySelector(`[data-rules="${event.target.id}"]`);
    for (const rule of list ? list.children : []) {
        rule.classList.toggle('is-met', Rules[rule.dataset.rule](event.target.value));
    }
});

/* Açık bırakılan şifre, form gönderilirken yeniden gizlenir. */
document.addEventListener('submit', event => {
    for (const eye of event.target.querySelectorAll('[data-reveal][aria-pressed="true"]')) {
        reveal(eye, false);
    }
}, true);

/* Üç boyutlu eğilme: kart, imlecin olduğu köşeye doğru birkaç derece döner. */
const Lean = 7;
let leaning = null;

function straighten() {
    leaning?.style.removeProperty('--lean-x');
    leaning?.style.removeProperty('--lean-y');
    leaning = null;
}

document.addEventListener('pointermove', event => {
    const card = mouse.matches && !calm.matches ? event.target.closest?.('[data-lean]') : null;
    if (card !== leaning) {
        straighten();
    }
    if (!card) {
        return;
    }

    leaning = card;
    const box = card.getBoundingClientRect();
    card.style.setProperty('--lean-x', `${((0.5 - (event.clientY - box.top) / box.height) * Lean).toFixed(2)}deg`);
    card.style.setProperty('--lean-y', `${(((event.clientX - box.left) / box.width - 0.5) * Lean).toFixed(2)}deg`);
}, { passive: true });
document.documentElement.addEventListener('pointerleave', straighten);
