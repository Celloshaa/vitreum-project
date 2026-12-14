import { useState } from "react";
import { useMutation } from "@tanstack/react-query";
import {
  changeInstagramMessagingSettings, readInstagramMessagingSettings,
  type InstagramMessagingSettings, type InstagramMessagingSettingsChange
} from "@/api/instagramMessagingProfile";
import { ActionButton } from "@/shared/ActionButton";

type Menu = NonNullable<InstagramMessagingSettings["menu"]>[number];
type MenuButton = NonNullable<Menu["buttons"]>[number];
type Questions = NonNullable<InstagramMessagingSettings["iceBreakers"]>;
type Changes = Omit<InstagramMessagingSettingsChange, "requestId">;
const fieldClass = "w-full rounded-xl border border-white/20 bg-black/20 px-3 py-2 text-foreground";
const newButton = (): MenuButton => ({ title: "", type: 0 });

function MenuEditor({ menus, onChange, onSave, pending }: {
  menus: Menu[];
  onChange: (menus: Menu[]) => void;
  onSave: (changes: Changes) => void;
  pending: boolean;
}) {
  function edit(index: number, patch: Partial<Menu>) {
    onChange(menus.map((menu, current) => current === index ? { ...menu, ...patch } : menu));
  }

  return <form className="space-y-3" onSubmit={(event) => {
    event.preventDefault();
    onSave(menus.length ? { menu: menus } : { clearMenu: true });
  }}>
    <h3 className="font-medium">Persistent menu</h3>
    {!menus.length && <p>No menu entries.</p>}
    {menus.map((menu, index) => {
      const buttons = menu.buttons ?? [];
      function editButton(buttonIndex: number, value: MenuButton) {
        edit(index, { buttons: buttons.map((button, current) => current === buttonIndex ? value : button) });
      }
      return <fieldset key={index} className="space-y-2 rounded-xl border border-white/15 p-3">
        <legend>Menu entry {index + 1}</legend>
        <label className="block"><span>Locale</span><input className={fieldClass} value={menu.locale ?? ""} required
          placeholder="default or es_ES" onChange={(event) => edit(index, { locale: event.target.value })} /></label>
        <label className="flex items-center gap-2"><input type="checkbox" checked={menu.composerInputDisabled ?? false}
          onChange={(event) => edit(index, { composerInputDisabled: event.target.checked })} /> Disable message composer</label>
        {buttons.map((button, buttonIndex) => <fieldset key={buttonIndex} className="space-y-2 rounded-xl border border-white/15 p-3">
          <legend>Menu button {buttonIndex + 1}</legend>
          <label className="block"><span>Button title</span><input className={fieldClass} value={button.title ?? ""}
            required maxLength={30} onChange={(event) => editButton(buttonIndex, { ...button, title: event.target.value })} /></label>
          <label className="block"><span>Button type</span><select className={fieldClass} value={button.type ?? 0}
            onChange={(event) => editButton(buttonIndex, { type: event.target.value === "1" ? 1 : 0, title: button.title ?? "" })}>
            <option value="0">Open link</option><option value="1">Send button response</option>
          </select></label>
          {button.type === 1 ? <label className="block"><span>Response payload</span><input className={fieldClass}
            value={button.payload ?? ""} maxLength={1000} required onChange={(event) => editButton(buttonIndex, { ...button, payload: event.target.value })} /></label>
            : <>
              <label className="block"><span>Link URL</span><input className={fieldClass} type="url" pattern="https?://.*"
                value={button.url ?? ""} required onChange={(event) => editButton(buttonIndex, { ...button, url: event.target.value })} /></label>
              <label className="block"><span>Web view height</span><select className={fieldClass} value={button.webviewHeight ?? ""}
                onChange={(event) => {
                  const height = event.target.value;
                  editButton(buttonIndex, { type: 0, title: button.title ?? "", url: button.url ?? "",
                    ...(height ? { webviewHeight: height === "0" ? 0 : height === "1" ? 1 : 2 } : {}) });
                }}>
                <option value="">Instagram default</option><option value="0">Compact</option>
                <option value="1">Tall</option><option value="2">Full</option>
              </select></label>
            </>}
          {buttons.length > 1 && <button className="underline" type="button" onClick={() =>
            edit(index, { buttons: buttons.filter((_, current) => current !== buttonIndex) })}>Remove button</button>}
        </fieldset>)}
        <div className="flex flex-wrap gap-3">
          {buttons.length < 20 && <button className="underline" type="button" onClick={() =>
            edit(index, { buttons: [...buttons, newButton()] })}>Add menu button</button>}
          <button className="underline" type="button" onClick={() => onChange(menus.filter((_, current) => current !== index))}>Remove menu entry</button>
        </div>
      </fieldset>;
    })}
    <div className="flex flex-wrap gap-3">
      <ActionButton type="button" quiet onClick={() => onChange([...menus, { locale: menus.length ? "" : "default", buttons: [newButton()] }])}>
        Add menu locale
      </ActionButton>
      <ActionButton type="submit" disabled={pending}>{menus.length ? "Save persistent menu" : "Clear persistent menu"}</ActionButton>
    </div>
  </form>;
}

export function InstagramMessagingSettingsPanel() {
  const [menu, setMenu] = useState<Menu[]>([]);
  const [questions, setQuestions] = useState<Questions>([]);
  const [intent, setIntent] = useState<{ fingerprint: string; requestId: string }>();
  const read = useMutation({ mutationFn: readInstagramMessagingSettings, onSuccess: settings => {
    setMenu(settings.menu ?? []);
    setQuestions(settings.iceBreakers ?? []);
  } });
  const save = useMutation({
    mutationFn: (command: InstagramMessagingSettingsChange) => changeInstagramMessagingSettings(command),
    onSuccess: (result) => {
      if (result.state === "succeeded" || result.state === "reconciled") setIntent(undefined);
    }
  });

  function submit(changes: Changes) {
    const fingerprint = JSON.stringify(changes);
    const requestId = fingerprint === intent?.fingerprint ? intent.requestId : crypto.randomUUID();
    setIntent({ fingerprint, requestId });
    save.mutate({ ...changes, requestId });
  }

  return <details>
    <summary className="cursor-pointer">Instagram messaging settings</summary>
    <div className="my-3 space-y-4">
      <ActionButton type="button" quiet disabled={read.isPending || save.isPending} onClick={() => read.mutate()}>
        {read.data ? "Reload messaging settings" : "Load messaging settings"}
      </ActionButton>
      {read.isError && <p role="alert">{read.error.message}</p>}
      {read.data && <>
        <MenuEditor menus={menu} onChange={setMenu} onSave={submit} pending={save.isPending} />
        <form className="space-y-2" onSubmit={(event) => {
          event.preventDefault();
          submit(questions.length ? { iceBreakers: questions } : { clearIceBreakers: true });
        }}>
          <h3 className="font-medium">Conversation starters</h3>
          {questions.map((question, index) => <fieldset key={index} className="space-y-2 rounded-xl border border-white/15 p-3">
            <legend>Starter {index + 1}</legend>
            <label className="block"><span>Question</span><input className={fieldClass} value={question.question ?? ""} required maxLength={80}
              onChange={(event) => setQuestions(questions.map((item, current) => current === index
                ? { ...item, question: event.target.value } : item))} /></label>
            <label className="block"><span>Response payload</span><input className={fieldClass} value={question.payload ?? ""} required maxLength={1000}
              onChange={(event) => setQuestions(questions.map((item, current) => current === index
                ? { ...item, payload: event.target.value } : item))} /></label>
            <button type="button" className="underline" onClick={() => setQuestions(questions.filter((_, current) => current !== index))}>Remove starter</button>
          </fieldset>)}
          <div className="flex flex-wrap gap-3">
            {questions.length < 4 && <ActionButton type="button" quiet onClick={() =>
              setQuestions([...questions, { question: "", payload: "" }])}>Add a conversation starter</ActionButton>}
            <ActionButton type="submit" disabled={save.isPending}>
              {questions.length ? "Save conversation starters" : "Clear conversation starters"}
            </ActionButton>
          </div>
        </form>
      </>}
      {save.isError && <p role="alert">{save.error.message}</p>}
      {save.isSuccess && <p role="status">{["succeeded", "reconciled"].includes(save.data.state ?? "")
        ? "Instagram messaging settings saved." : "The settings change is unconfirmed."}</p>}
    </div>
  </details>;
}
