const focusableSelector = [
    'a[href]',
    'button:not([disabled])',
    'textarea:not([disabled])',
    'input:not([disabled])',
    'select:not([disabled])',
    '[tabindex]:not([tabindex="-1"])'
].join(',');

// Fields only: what a person types into or picks from, not inputs that act like buttons.
const fieldSelector = [
    'input:not([disabled]):not([type="hidden"]):not([type="button"]):not([type="submit"]):not([type="reset"]):not([type="image"]):not([type="file"])',
    'textarea:not([disabled])',
    'select:not([disabled])',
    '[contenteditable]:not([contenteditable="false"])'
].join(',');

/**
 * Traps Tab inside `container` and, with `focusOnActivate`, focuses its first field, else `focusTarget`.
 *
 * `focusTarget` takes focus on the trap's behalf (a dialog's panel); without one, the container does. Shift+Tab
 * from it wraps to the last element instead of leaving the trap. With `focusFirstField` false, `focusTarget` takes
 * focus even when there is a field.
 */
export function activateFocusTrap(container, focusOnActivate, focusTarget, focusFirstField = true) {
    if (!container) {
        return;
    }

    deactivateFocusTrap(container);

    const target = focusTarget ?? container;

    const trap = event => {
        if (event.key !== 'Tab') {
            return;
        }

        const focusableElements = Array.from(container.querySelectorAll(focusableSelector))
            .filter(element => element.offsetParent !== null || element === document.activeElement);

        if (focusableElements.length === 0) {
            event.preventDefault();
            target.focus();
            return;
        }

        const firstElement = focusableElements[0];
        const lastElement = focusableElements[focusableElements.length - 1];
        const onTrapItself = document.activeElement === target || document.activeElement === container;

        if (event.shiftKey && (document.activeElement === firstElement || !container.contains(document.activeElement) || onTrapItself)) {
            event.preventDefault();
            lastElement.focus();
            return;
        }

        if (!event.shiftKey && document.activeElement === lastElement) {
            event.preventDefault();
            firstElement.focus();
        }
    };

    container.addEventListener('keydown', trap);
    container.devityFocusTrap = trap;

    if (focusOnActivate && focusFirstField) {
        focusFieldOrTarget(container, target);
    } else if (focusOnActivate) {
        target.focus({ preventScroll: true });
    }
}

export function deactivateFocusTrap(container) {
    if (!container?.devityFocusTrap) {
        return;
    }

    container.removeEventListener('keydown', container.devityFocusTrap);
    delete container.devityFocusTrap;
}

// Without a field, the trap takes focus itself, so an Enter that opened a dialog can't land on one of its buttons.
function focusFieldOrTarget(container, target) {
    const field = Array.from(container.querySelectorAll(fieldSelector))
        .find(isVisible);

    (field ?? target).focus({ preventScroll: !field });
}

function isVisible(element) {
    return element.offsetParent !== null || element === document.activeElement;
}
