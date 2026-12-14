import { useState } from "react";
import type { InstagramInboxSend } from "@/api/instagramInbox";

type Options = NonNullable<InstagramInboxSend["options"]>;
type Card = NonNullable<NonNullable<Options["cards"]>[number]>;
type Button = NonNullable<NonNullable<Card["buttons"]>[number]>;
const fieldClass = "w-full rounded-xl border border-white/20 bg-black/20 px-3 py-2 text-foreground";

function field(data: FormData, name: string) {
  return String(data.get(name) ?? "").trim();
}

function buttons(data: FormData, scope: string): Button[] {
  return data.getAll(`${scope}-button-title`).map((label, index) => {
    const type = field(data, `${scope}-button-${index}-kind`);
    const value = field(data, `${scope}-button-${index}-value`);
    const title = String(label).trim();
    return type === "link" ? { type: 0, title, url: value } : { type: 1, title, payload: value };
  });
}

export function readMessageOptions(data: FormData): Options | undefined {
  const attachmentName = field(data, "attachmentName");
  const humanAgent = data.has("humanAgent");
  const quickReplies = data.getAll("quick-title").map((title, index) => {
    const imageUrl = field(data, `quick-${index}-image`);
    return { title: String(title).trim(), payload: field(data, `quick-${index}-payload`), ...(imageUrl ? { imageUrl } : {}) };
  });
  const standaloneButtons = buttons(data, "message");
  const cards = data.getAll("card-title").map((title, index) => {
    const subtitle = field(data, `card-${index}-subtitle`);
    const imageUrl = field(data, `card-${index}-image`);
    const cardButtons = buttons(data, `card-${index}`);
    return { title: String(title).trim(), ...(subtitle ? { subtitle } : {}), ...(imageUrl ? { imageUrl } : {}),
      ...(cardButtons.length ? { buttons: cardButtons } : {}) };
  });
  const interactive = {
    ...(quickReplies.length ? { quickReplies } : {}),
    ...(standaloneButtons.length ? { buttons: standaloneButtons } : {})
  };
  const options = {
    ...(attachmentName ? { attachmentName } : {}),
    ...(humanAgent ? { humanAgent } : {}),
    ...(cards.length ? { cards } : {}),
    ...(quickReplies.length || standaloneButtons.length ? { interactive } : {})
  };
  return Object.keys(options).length ? options : undefined;
}

function ButtonFields({ scope, title }: { scope: string; title: string }) {
  const [count, setCount] = useState(0);
  return <fieldset className="space-y-2">
    <legend>{title}</legend>
    {Array.from({ length: count }, (_, index) => <fieldset key={index} className="rounded-xl border border-white/15 p-3">
      <legend>Button {index + 1}</legend>
      <label className="block"><span>Button text</span><input name={`${scope}-button-title`} required maxLength={20} className={fieldClass} /></label>
      <label className="block"><span>Button action</span><select name={`${scope}-button-${index}-kind`} className={fieldClass}>
        <option value="link">Open link</option><option value="postback">Send button response</option>
      </select></label>
      <label className="block"><span>Link or response payload</span><input name={`${scope}-button-${index}-value`} required className={fieldClass} /></label>
    </fieldset>)}
    {count < 3 && <button className="mr-3 underline" type="button" onClick={() => setCount(count + 1)}>Add button</button>}
    {count > 0 && <button className="underline" type="button" onClick={() => setCount(count - 1)}>Remove last button</button>}
  </fieldset>;
}

export function InstagramMessageOptions({ privateReply = false }: { privateReply?: boolean }) {
  const [format, setFormat] = useState("plain");
  const [quickReplies, setQuickReplies] = useState(0);
  const [cards, setCards] = useState(0);
  return <details className="space-y-2">
    <summary className="cursor-pointer">Interactive options</summary>
    <label className="block"><span>Message format</span><select className={fieldClass} value={format} onChange={(event) => {
      setFormat(event.target.value);
      setCards(event.target.value === "carousel" ? 1 : 0);
      setQuickReplies(event.target.value === "quick" ? 1 : 0);
    }}>
      <option value="plain">{privateReply ? "Text only" : "Text or media"}</option>
      <option value="quick">Quick replies</option>
      <option value="buttons">Action buttons</option>
      {!privateReply && <option value="carousel">Carousel cards</option>}
    </select></label>
    {format === "buttons" && <ButtonFields scope="message" title="Message buttons" />}
    {format === "carousel" && <div className="space-y-2">
      {Array.from({ length: cards }, (_, index) => <fieldset key={index} className="rounded-xl border border-white/15 p-3">
        <legend>Card {index + 1}</legend>
        <label className="block"><span>Card title</span><input name="card-title" required maxLength={80} className={fieldClass} /></label>
        <label className="block"><span>Subtitle</span><input name={`card-${index}-subtitle`} maxLength={80} className={fieldClass} /></label>
        <label className="block"><span>Image URL</span><input name={`card-${index}-image`} type="url" pattern="https://.*" className={fieldClass} /></label>
        <ButtonFields scope={`card-${index}`} title="Card buttons" />
      </fieldset>)}
      {cards < 10 && <button className="mr-3 underline" type="button" onClick={() => setCards(cards + 1)}>Add card</button>}
      {cards > 1 && <button className="underline" type="button" onClick={() => setCards(cards - 1)}>Remove last card</button>}
    </div>}
    {(format === "quick" || format === "carousel") && <div className="space-y-2">
      {Array.from({ length: quickReplies }, (_, index) => <fieldset key={index} className="rounded-xl border border-white/15 p-3">
        <legend>Quick reply {index + 1}</legend>
        <label className="block"><span>Quick reply text</span><input name="quick-title" required maxLength={20} className={fieldClass} /></label>
        <label className="block"><span>Quick reply payload</span><input name={`quick-${index}-payload`} required className={fieldClass} /></label>
        <label className="block"><span>Quick reply image URL</span><input name={`quick-${index}-image`} type="url" pattern="https://.*" className={fieldClass} /></label>
      </fieldset>)}
      {quickReplies < 13 && <button className="mr-3 underline" type="button" onClick={() => setQuickReplies(quickReplies + 1)}>Add quick reply</button>}
      {quickReplies > (format === "quick" ? 1 : 0) &&
        <button className="underline" type="button" onClick={() => setQuickReplies(quickReplies - 1)}>Remove last quick reply</button>}
    </div>}
    {!privateReply && <label className="flex items-center gap-2"><input name="humanAgent" type="checkbox" />
      Human support reply outside the standard window
    </label>}
  </details>;
}
