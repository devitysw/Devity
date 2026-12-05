// DevityDialog's focus return and its SubmitOnEnter, which needs to tell a field from a button.

// Panels of the open dialogs, in the order they opened.
const openPanels = [];

/** Remembers what has focus as the dialog opens, before it takes focus itself. */
export function rememberFocus(panel) {
    if (!panel) {
        return;
    }

    panel.devityFocusBefore = document.activeElement;
    removeOpenPanel(panel);
    openPanels.push(panel);
}

/**
 * Gives focus back as the dialog closes (its panel is already data-active=False), to what had it
 * before, or else to the dialog it was over, so Escape goes on working there.
 */
export function returnFocus(panel) {
    if (!panel) {
        return;
    }

    const previous = panel.devityFocusBefore;
    delete panel.devityFocusBefore;
    removeOpenPanel(panel);

    // Focus has moved on, on purpose, e.g. to a dialog that opened as this one closed.
    const overlay = panel.parentElement ?? panel;
    const focused = document.activeElement;
    if (focused && focused !== document.body && !overlay.contains(focused)) {
        return;
    }

    if (canTakeFocusBack(previous)) {
        previous.focus({ preventScroll: true });

        if (document.activeElement === previous) {
            return;
        }
    }

    // The last one opened, or else the last open one on the page (one this script didn't see open).
    const under = openPanels.filter(other => other.isConnected && other.dataset.active === 'True').pop()
        ?? Array.from(document.querySelectorAll('[role=dialog][data-active=True]')).filter(other => other !== panel).pop();
    if (under) {
        focusDialog(under);
    }
}

// Not to something gone or hidden since (a menu item in a closed popup), or in a dialog that has closed as well.
function canTakeFocusBack(element) {
    return element
        && element !== document.body
        && element.isConnected
        && element.getClientRects().length > 0
        && !element.closest('[role=dialog][data-active=False]');
}

// The panel takes focus when it can (DevityDialog gives it tabindex=-1), or else the overlay around it.
function focusDialog(panel) {
    if (panel.hasAttribute('tabindex')) {
        panel.focus({ preventScroll: true });
    }

    if (document.activeElement !== panel) {
        panel.parentElement?.focus({ preventScroll: true });
    }
}

function removeOpenPanel(panel) {
    const index = openPanels.indexOf(panel);
    if (index !== -1) {
        openPanels.splice(index, 1);
    }
}

// Enter on these does what the control does, never submits as well.
const notFieldSelector = [
    'button',
    'a[href]',
    'summary',
    '[role=button]',
    '[role=link]',
    'input[type=button]',
    'input[type=submit]',
    'input[type=reset]',
    'input[type=image]',
    'input[type=file]'
].join(',');

// Enter there picks or confirms something in a list or menu.
const pickerSelector = '[role=listbox], [role=option], [role=menu], [role=menuitem], [role=combobox][aria-expanded=true]';

/**
 * SubmitOnEnter: Enter in a field of the dialog's body submits the dialog (through
 * DevityDialog.SubmitFromEnterInField). Enter on a button, link, file picker or option there does only what that
 * control does; in a textarea or editable text it starts a new line, and Ctrl+Enter or Cmd+Enter submits.
 */
export function submitOnEnterFromFields(body, dialog) {
    if (!body) {
        return;
    }

    if (body.devitySubmitOnEnter) {
        body.removeEventListener('keydown', body.devitySubmitOnEnter);
    }

    const listener = event => {
        if (event.key !== 'Enter' || event.isComposing || event.repeat || event.defaultPrevented) {
            return;
        }

        const target = event.target;

        // A dialog inside this one's content has its own body.
        if (!(target instanceof Element) || target.closest('.devity-dialog-body') !== body) {
            return;
        }

        if (isSubmittingField(target, event)) {
            body.devityEnterField = target;
            dialog.invokeMethodAsync('SubmitFromEnterInField');
        }
    };

    body.addEventListener('keydown', listener);
    body.devitySubmitOnEnter = listener;
}

/**
 * SubmitOnEnter, after a submit that left the dialog open (the input was refused, the save failed): gives the field
 * Enter was pressed in its focus back from the body, which took it to commit the field's value. Not if focus has
 * moved on since, or the field is gone.
 */
export function refocusEnterField(body) {
    if (!body) {
        return;
    }

    const field = body.devityEnterField;
    delete body.devityEnterField;

    if (field?.isConnected && body.contains(field) && document.activeElement === body) {
        field.focus({ preventScroll: true });
    }
}

function isSubmittingField(element, event) {
    if (element.matches(notFieldSelector) || element.closest(pickerSelector)) {
        return false;
    }

    if (element.matches('textarea') || element.isContentEditable) {
        return event.ctrlKey || event.metaKey;
    }

    return element.matches('input, select');
}
