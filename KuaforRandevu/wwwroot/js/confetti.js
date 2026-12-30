/* Randevu oluşunca bir kez patlayan konfeti. Hareketi azaltmayı seçenlerde hiç çizilmez. */
const Colors = ['#D4FF3A', '#0C5A45', '#86B800', '#083B2E', '#9FD3BE'];
const Count = 110;
const Life = 1900;

export function burst() {
    if (matchMedia('(prefers-reduced-motion: reduce)').matches) {
        return;
    }

    const canvas = document.createElement('canvas');
    canvas.setAttribute('aria-hidden', 'true');
    canvas.style.cssText = 'position:fixed;inset:0;width:100%;height:100%;pointer-events:none;z-index:50';
    const ratio = Math.min(devicePixelRatio, 2);
    canvas.width = innerWidth * ratio;
    canvas.height = innerHeight * ratio;
    document.documentElement.append(canvas);

    const pen = canvas.getContext('2d');
    pen.scale(ratio, ratio);
    const bits = Array.from({ length: Count }, (_, index) => {
        const left = index % 2 === 0;
        const angle = (left ? -1.05 : -2.09) + (Math.random() - 0.5) * 0.75;
        const speed = 0.55 + Math.random() * 0.75;
        return {
            x: left ? 0 : innerWidth,
            y: innerHeight * 0.62,
            vx: Math.cos(angle) * speed * Math.min(innerWidth / 1100, 1.2),
            vy: Math.sin(angle) * speed,
            size: 6 + Math.random() * 7,
            spin: Math.random() * 6,
            color: Colors[index % Colors.length]
        };
    });

    const start = performance.now();
    function draw(now) {
        const age = Math.max(0, now - start);
        pen.clearRect(0, 0, innerWidth, innerHeight);
        pen.globalAlpha = Math.min(1, (Life - age) / 500);
        for (const bit of bits) {
            const turn = bit.spin + age / 130;
            pen.save();
            pen.translate(bit.x + bit.vx * age, bit.y + bit.vy * age + 0.00062 * age * age);
            pen.rotate(turn / 2);
            pen.scale(1, Math.cos(turn));
            pen.fillStyle = bit.color;
            pen.fillRect(-bit.size / 2, -bit.size / 3, bit.size, bit.size / 1.5);
            pen.restore();
        }

        if (age < Life - 20) {
            requestAnimationFrame(draw);
        } else {
            canvas.remove();
        }
    }
    requestAnimationFrame(draw);
}
