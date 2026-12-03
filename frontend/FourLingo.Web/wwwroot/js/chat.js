export function getSavedConversationId() {
    try {
        return window.localStorage.getItem("fourlingo.chat.conversationId");
    } catch {
        return null;
    }
}

export function saveConversationId(id) {
    try {
        if (id) {
            window.localStorage.setItem("fourlingo.chat.conversationId", id);
        } else {
            window.localStorage.removeItem("fourlingo.chat.conversationId");
        }
    } catch {
        // Игнорируем ограничения storage в приватном режиме
    }
}

export function scrollToBottom(element) {
    if (!element) {
        return;
    }
    element.scrollTop = element.scrollHeight;
}
