// Per DOMBrowserView. Nothing here writes attributes, transport messages or storage.
export class PasswordShadow {
  #fields = new Map();

  input(element, focus, action) {
    if (!element?.isConnected || element.tagName !== "INPUT" || !focus) return;
    let field = this.#fields.get(element);
    if (element.type !== "password" && !field) return;
    if (action.kind !== "text" && (action.kind !== "key" || action.phase !== "down")) return;
    if (focus.start === null || focus.end === null) return;

    const inserted = action.kind === "text" ? action.text :
      action.key.length === 1 && !(action.modifiers & 7) ? action.key : undefined;
    const deleting = action.kind === "key" && ["Backspace", "Delete"].includes(action.key);
    if (inserted === undefined && !deleting) return;

    const length = element.value.length;
    if (!field) {
      if (inserted === undefined || focus.start !== 0 || focus.end !== length) return;
      field = { value: "", caret: 0, focus: null, display: undefined };
      this.#fields.set(element, field);
    }

    const synchronized = focus !== field.focus && length === field.value.length;
    let start = synchronized ? focus.start : field.caret;
    let end = synchronized ? focus.end : field.caret;
    if (deleting && start === end) {
      if (action.modifiers) {
        this.#forget(element, field);
        return;
      }
      if (action.key === "Backspace") start = Math.max(0, start - 1);
      else end = Math.min(field.value.length, end + 1);
    }
    const addition = inserted ?? "";
    field.value = field.value.slice(0, start) + addition + field.value.slice(end);
    field.caret = start + addition.length;
    field.focus = focus;
  }

  refresh() {
    for (const [element, field] of this.#fields) {
      if (!element.isConnected || !["password", "text"].includes(element.type)) {
        this.#forget(element, field);
        continue;
      }
      const current = element.value;
      if (element.type === "text" && current.length === field.value.length) {
        element.value = field.value;
        field.display = field.value;
      } else if (current === field.display) {
        element.value = "*".repeat(current.length);
        field.display = undefined;
      }
    }
  }

  clear() {
    for (const [element, field] of this.#fields) this.#forget(element, field);
  }

  has(element) {
    return this.#fields.has(element);
  }

  #forget(element, field) {
    if (field.display !== undefined && element.value === field.display) {
      element.value = "*".repeat(field.display.length);
    }
    this.#fields.delete(element);
  }
}
