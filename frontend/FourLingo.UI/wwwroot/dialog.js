const previousFocus = new WeakMap();
const keyHandlers = new WeakMap();
const activeDialogs = new WeakSet();
const focusableSelector =
    'button:not([disabled]), [href], input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])';

let scrollLockCount = 0;
let savedOverflow = "";

function lockBodyScroll() {
    if (scrollLockCount === 0) {
        savedOverflow = document.body.style.overflow;
        document.body.style.overflow = "hidden";
    }
    scrollLockCount += 1;
}

function unlockBodyScroll() {
    scrollLockCount = Math.max(0, scrollLockCount - 1);
    if (scrollLockCount === 0) {
        document.body.style.overflow = savedOverflow;
        savedOverflow = "";
    }
}

function getFocusable(dialog) {
    return [...dialog.querySelectorAll(focusableSelector)]
        .filter((item) => item.getClientRects().length > 0 && item.getAttribute("aria-hidden") !== "true");
}

export function activateDialog(dialog) {
    if (!(dialog instanceof HTMLElement) || !dialog.isConnected || activeDialogs.has(dialog)) {
        return;
    }

    activeDialogs.add(dialog);
    previousFocus.set(dialog, document.activeElement);
    lockBodyScroll();

    const onKeyDown = (event) => {
        if (event.key !== "Tab") {
            return;
        }

        const items = getFocusable(dialog);
        if (items.length === 0) {
            event.preventDefault();
            dialog.focus();
            return;
        }

        const first = items[0];
        const last = items[items.length - 1];
        if (event.shiftKey && (document.activeElement === first || !dialog.contains(document.activeElement))) {
            event.preventDefault();
            last.focus();
        } else if (!event.shiftKey && (document.activeElement === last || !dialog.contains(document.activeElement))) {
            event.preventDefault();
            first.focus();
        }
    };

    keyHandlers.set(dialog, onKeyDown);
    dialog.addEventListener("keydown", onKeyDown);
    (getFocusable(dialog)[0] ?? dialog).focus();
}

export function deactivateDialog(dialog) {
    if (!(dialog instanceof HTMLElement) || !activeDialogs.has(dialog)) {
        return;
    }

    activeDialogs.delete(dialog);

    const onKeyDown = keyHandlers.get(dialog);
    if (onKeyDown) {
        dialog.removeEventListener("keydown", onKeyDown);
        keyHandlers.delete(dialog);
    }

    const target = previousFocus.get(dialog);
    if (target instanceof HTMLElement && target.isConnected && document.contains(target)) {
        target.focus();
    }
    previousFocus.delete(dialog);
    unlockBodyScroll();
}
