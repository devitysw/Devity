// Devity.Blazor's JS initializer (loaded by blazor.web.js for every app that references the package).
//
// It drives <DevityReconnectModal>, and does nothing on a page without it. It is still loaded on every page,
// though: blazor.web.js imports each package's *.lib.module.js before it starts, and does not start at all if an
// import fails. An app that ships its own build of blazor.web.js without dynamic import() (ChurchApp's copy for old
// TVs) must let that import resolve to nothing, or Blazor never starts.
//
// Built for blue/green deploys, where every deploy drops every circuit:
//   - nothing shows for the first ~2 s ("quiet"): most deploy reconnects finish in that time;
//   - the server no longer has the circuit ("rejected"): resume it if the server kept its state, else reload;
//   - the server does not answer ("failed"): poll it with backoff, never give up, then reconnect or reload;
//   - no Retry button anywhere: displays and forgotten tabs recover on their own.

const ModalId = 'components-reconnect-modal';
const MarkerClass = 'devity-reconnect';

let dialog = null;
let state = 'connected';
let quietTimer = null;
let polling = false;
let wakePoll = null;

function findDialog() {
    const element = document.getElementById(ModalId);
    return element && element.classList.contains(MarkerClass) ? element : null;
}

export function beforeWebStart(options) {
    if (!findDialog()) {
        return;
    }

    // Fast at first (a deploy takes a second or two), then every 3 s; after that the "failed" poll takes over.
    options.circuit = options.circuit || {};
    options.circuit.reconnectionOptions = Object.assign({}, options.circuit.reconnectionOptions, {
        maxRetries: 30,
        retryIntervalMilliseconds: (previousAttempts, maxRetries) =>
            previousAttempts >= maxRetries ? null : previousAttempts < 5 ? 1000 : 3000,
    });
}

export function afterWebStarted() {
    dialog = findDialog();
    if (!dialog) {
        return;
    }

    dialog.addEventListener('components-reconnect-state-changed', event => onFrameworkState(event.detail.state));
    // Escape would close the modal while there is still nothing to interact with.
    dialog.addEventListener('cancel', event => event.preventDefault());
    document.addEventListener('visibilitychange', () => {
        if (document.visibilityState !== 'visible') {
            return;
        }

        if (state === 'waiting' && wakePoll) {
            wakePoll();
        } else if (state === 'paused') {
            resumeOrReload();
        }
    });
    setState('connected');
}

function onFrameworkState(frameworkState) {
    switch (frameworkState) {
        case 'show':
            if (state === 'connected') {
                setState('quiet');
                const quietMs = parseInt(dialog.dataset.quietMs || '2000', 10);
                quietTimer = setTimeout(() => {
                    if (state === 'quiet') {
                        setState('reconnecting');
                        open();
                    }
                }, quietMs);
            }
            break;
        case 'retrying':
            break;
        case 'hide':
            clearQuiet();
            setState('connected');
            close();
            break;
        case 'failed':
            clearQuiet();
            setState('waiting');
            open();
            poll();
            break;
        case 'rejected':
            resumeOrReload();
            break;
        case 'paused':
            clearQuiet();
            setState('paused');
            open();
            if (document.visibilityState === 'visible') {
                resumeOrReload();
            }
            break;
        case 'resume-failed':
            reloadWhenServerAnswers();
            break;
    }
}

// The server answered but no longer has this circuit (a deploy moved traffic to the other copy, or it restarted).
async function resumeOrReload() {
    const wasQuiet = state === 'quiet';
    clearQuiet();
    setState('reloading');
    if (!wasQuiet) {
        open();
    }

    try {
        if (await window.Blazor.resumeCircuit()) {
            setState('connected');
            close();
            return;
        }
    } catch {
        // Resume is not possible (no persisted state, or not supported): reload below.
    }

    await reloadWhenServerAnswers();
}

async function reloadWhenServerAnswers() {
    if (await serverAnswers()) {
        location.reload();
        return;
    }

    // Reloading now would show the browser's own error page, which never recovers. Wait for the server instead.
    setState('waiting');
    open();
    poll();
}

async function poll() {
    if (polling) {
        return;
    }

    polling = true;
    let delay = 1000;
    try {
        while (state === 'waiting') {
            if (await serverAnswers()) {
                try {
                    if (await window.Blazor.reconnect()) {
                        return; // The framework sends 'hide'.
                    }
                } catch {
                    // Not reachable after all: keep polling.
                    await sleep(delay);
                    continue;
                }

                await resumeOrReload();
                return;
            }

            await sleep(delay);
            delay = Math.min(delay * 2, 15000);
        }
    } finally {
        polling = false;
    }
}

async function serverAnswers() {
    try {
        const response = await fetch(new URL('_blazor/initializers', document.baseURI), { cache: 'no-store' });
        return response.ok;
    } catch {
        return false;
    }
}

function sleep(ms) {
    return new Promise(resolve => {
        const timer = setTimeout(done, ms);
        wakePoll = done;

        function done() {
            clearTimeout(timer);
            wakePoll = null;
            resolve();
        }
    });
}

function setState(newState) {
    state = newState;
    dialog.dataset.state = newState;
    for (const element of dialog.querySelectorAll('[data-devity-reconnect-for]')) {
        element.hidden = !element.dataset.devityReconnectFor.split(/\s+/).includes(newState);
    }
}

function clearQuiet() {
    if (quietTimer) {
        clearTimeout(quietTimer);
        quietTimer = null;
    }
}

function open() {
    if (!dialog.open && typeof dialog.showModal === 'function') {
        dialog.showModal();
    }
}

function close() {
    if (dialog.open) {
        dialog.close();
    }
}
