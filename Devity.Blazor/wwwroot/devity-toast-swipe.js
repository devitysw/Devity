// How far a press has to move before it counts as a swipe, so taps and clicks still work.
const dragThreshold = 8;
// A swipe past this share of the toast's width (or height) dismisses it...
const dismissShare = 0.35;
// ...and so does a quick flick past this distance and speed (pixels per millisecond).
const flickDistance = 24;
const flickSpeed = 0.5;
// Moving against an allowed direction still moves the toast a little, so it doesn't feel stuck.
const resistance = 0.2;
const settleMilliseconds = 200;

const interactiveSelector = 'button, a[href], input, textarea, select, label, [contenteditable]:not([contenteditable="false"])';

const swipes = new WeakMap();

/**
 * Lets the toasts inside `container` be swiped away. A toast is any element with a `data-devity-toast` attribute
 * holding its id; `onDismiss(id)` is called once one is swiped far enough. `directions` lists where toasts may go,
 * as words from `left right up down`; a toast's `--devity-toast-swipe` custom property overrides it (`none` turns
 * swiping off for that toast).
 */
export function enableToastSwipe(container, dotNetRef, directions) {
    if (!container) {
        return;
    }

    disableToastSwipe(container);

    let drag = null;

    const allowedFor = toast => {
        const override = getComputedStyle(toast).getPropertyValue('--devity-toast-swipe').trim();
        const words = (override || directions || '').split(/\s+/);
        return new Set(words.filter(word => ['left', 'right', 'up', 'down'].includes(word)));
    };

    const place = (toast, offset, axis, size) => {
        toast.style.translate = axis === 'x' ? `${offset}px 0` : `0 ${offset}px`;
        toast.style.opacity = String(1 - Math.min(Math.abs(offset) / size, 1) * 0.6);
    };

    const settle = (toast, translate, opacity) => {
        toast.style.transition = `translate ${settleMilliseconds}ms ease-out, opacity ${settleMilliseconds}ms ease-out`;
        toast.style.translate = translate;
        toast.style.opacity = opacity;
    };

    const onPointerDown = event => {
        if (drag || event.button !== 0 || event.target.closest(interactiveSelector)) {
            return;
        }

        const toast = event.target.closest('[data-devity-toast]');

        if (!toast || !container.contains(toast) || toast.hasAttribute('data-devity-swiped')) {
            return;
        }

        const allowed = allowedFor(toast);

        if (allowed.size === 0) {
            return;
        }

        drag = { toast, allowed, pointerId: event.pointerId, startX: event.clientX, startY: event.clientY, axis: null, offset: 0, time: 0, size: 1 };
    };

    const onPointerMove = event => {
        if (!drag || event.pointerId !== drag.pointerId) {
            return;
        }

        const dx = event.clientX - drag.startX;
        const dy = event.clientY - drag.startY;

        if (!drag.axis) {
            if (Math.max(Math.abs(dx), Math.abs(dy)) < dragThreshold) {
                return;
            }

            const axis = Math.abs(dx) > Math.abs(dy) ? 'x' : 'y';
            const canMove = axis === 'x'
                ? drag.allowed.has('left') || drag.allowed.has('right')
                : drag.allowed.has('up') || drag.allowed.has('down');

            if (!canMove) {
                drag = null;
                return;
            }

            const rect = drag.toast.getBoundingClientRect();
            drag.axis = axis;
            drag.size = Math.max(axis === 'x' ? rect.width : rect.height, 1);
            try {
                drag.toast.setPointerCapture(event.pointerId);
            } catch {
                // The pointer is already gone; the toast still follows the events that do arrive.
            }
            drag.toast.style.transition = 'none';
            drag.toast.setAttribute('data-devity-swiping', '');
            // A mouse drag starts a text selection on its way; a swipe isn't one.
            window.getSelection()?.removeAllRanges();
        }

        const raw = drag.axis === 'x' ? dx : dy;
        const direction = drag.axis === 'x' ? (raw < 0 ? 'left' : 'right') : (raw < 0 ? 'up' : 'down');
        const offset = drag.allowed.has(direction) ? raw : raw * resistance;

        drag.speed = (offset - drag.offset) / Math.max(event.timeStamp - drag.time, 1);
        drag.offset = offset;
        drag.time = event.timeStamp;
        event.preventDefault();
        place(drag.toast, offset, drag.axis, drag.size);
    };

    const finish = (event, cancelled) => {
        if (!drag || event.pointerId !== drag.pointerId) {
            return;
        }

        const { toast, axis, offset, size, allowed } = drag;
        const speed = drag.speed ?? 0;
        drag = null;

        if (!axis) {
            return;
        }

        toast.removeAttribute('data-devity-swiping');

        const direction = axis === 'x' ? (offset < 0 ? 'left' : 'right') : (offset < 0 ? 'up' : 'down');
        const far = Math.abs(offset) >= size * dismissShare;
        // A flick counts only while still moving the same way it is pointing.
        const flick = Math.abs(offset) >= flickDistance && Math.abs(speed) >= flickSpeed && Math.sign(speed) === Math.sign(offset);

        if (cancelled || !allowed.has(direction) || !(far || flick)) {
            settle(toast, '', '');
            return;
        }

        // The leave animation would start again from the toast's resting place, so it stops here (see app.css).
        toast.setAttribute('data-devity-swiped', '');
        const away = `${Math.sign(offset) * 120}%`;
        settle(toast, axis === 'x' ? `${away} 0` : `0 ${away}`, '0');

        dotNetRef.invokeMethodAsync('DismissSwipedToast', toast.getAttribute('data-devity-toast'))
            .catch(() => {
                // The circuit is gone, and the toast with it.
            });
    };

    const onPointerUp = event => finish(event, false);
    const onPointerCancel = event => finish(event, true);

    // A toast dragged with the mouse would otherwise also start a text selection or a native drag.
    const onDragStart = event => {
        if (event.target.closest?.('[data-devity-toast]')) {
            event.preventDefault();
        }
    };

    container.addEventListener('pointerdown', onPointerDown);
    container.addEventListener('pointermove', onPointerMove);
    container.addEventListener('pointerup', onPointerUp);
    container.addEventListener('pointercancel', onPointerCancel);
    container.addEventListener('dragstart', onDragStart);

    swipes.set(container, () => {
        container.removeEventListener('pointerdown', onPointerDown);
        container.removeEventListener('pointermove', onPointerMove);
        container.removeEventListener('pointerup', onPointerUp);
        container.removeEventListener('pointercancel', onPointerCancel);
        container.removeEventListener('dragstart', onDragStart);
    });
}

export function disableToastSwipe(container) {
    const disable = container && swipes.get(container);

    if (disable) {
        disable();
        swipes.delete(container);
    }
}
