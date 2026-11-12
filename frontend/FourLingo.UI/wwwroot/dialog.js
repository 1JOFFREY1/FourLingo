const previousFocus = new WeakMap();
const keyHandlers = new WeakMap();
const focusableSelector =
    'button:not([disabled]), [href], input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])';

export function activateDialog(dialog) {
    previousFocus.set(dialog, document.activeElement);
    const onKeyDown = (event) => {
        if (event.key !== "Tab") {
            return;
        }

        const items = [...dialog.querySelectorAll(focusableSelector)]
            .filter((item) => item.getClientRects().length > 0 && item.getAttribute("aria-hidden") !== "true");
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
    const focusable = dialog.querySelector(focusableSelector);
    (focusable ?? dialog).focus();
}

export function deactivateDialog(dialog) {
    const onKeyDown = keyHandlers.get(dialog);
    if (onKeyDown) {
        dialog.removeEventListener("keydown", onKeyDown);
        keyHandlers.delete(dialog);
    }

    const target = previousFocus.get(dialog);
    if (target instanceof HTMLElement && document.contains(target)) {
        target.focus();
    }
    previousFocus.delete(dialog);
}
