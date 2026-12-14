// Use FloeBrowser's existing DOM hit-testing, drag queue and document fence.
export function bindTouchInput(view) {
  const action = (phase, point) => ({
    kind: "pointer", touch: true, phase, point, button: "left",
    buttons: phase === "up" ? 0 : 1, modifiers: 0, clicks: 1,
  });

  view.listen(view.inputSurface, "pointerdown", event => {
    if (event.pointerType !== "touch" || !event.isPrimary || !view.controlled || !view.ready) return;
    const hit = view.hit(event);
    if (!hit || hit.target.closest("select")) return;
    const point = view.point(hit);
    if (!point) return;

    event.preventDefault();
    view.inputSurface.setPointerCapture(event.pointerId);
    view.inputEngaged = true;
    view.heldInput = true;
    if (hit.target.closest('input, textarea, [contenteditable="true"]')) {
      view.sourceFocus = undefined;
      view.clearProxy();
      view.sink.focus({ preventScroll: true });
    }
    const drag = { target: hit.target, node: point.node, touchID: event.pointerId, active: true, inFlight: 0 };
    view.drag = drag;
    void view.sendDragAction(action("down", point), drag);
  });

  view.listen(view.inputSurface, "pointermove", event => {
    const drag = view.drag;
    if (drag?.touchID !== event.pointerId || !drag.active) return;
    const point = view.dragPoint(event, drag);
    if (!point) return;
    drag.queued = action("move", point);
    if (!drag.inFlight) view.flushDragMove();
  });

  view.listen(view.inputSurface, "pointerup", event => {
    const drag = view.drag;
    if (drag?.touchID !== event.pointerId || !drag.active) return;
    view.flushDragMove();
    drag.active = false;
    void view.sendDragAction(action("up", { node: drag.node, space: "viewport", x: 0, y: 0 }), drag).then(() => {
      if (view.drag === drag) view.drag = undefined;
    });
  });

  view.listen(view.inputSurface, "pointercancel", event => {
    if (view.drag?.touchID === event.pointerId) view.cancelInput();
  });
}
