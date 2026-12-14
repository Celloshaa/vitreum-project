import { useState } from "react";

type TagPosition = { x?: number; y?: number; mediaIndex?: number };

export function readPublishingTags(fields: FormData) {
  const userTags: (TagPosition & { username: string })[] = [];
  const productTags: (TagPosition & { productId: string })[] = [];
  fields.getAll("tag-kind").forEach((value, index) => {
    const target = String(fields.get(`tag-${index}-target`) ?? "").trim();
    const x = String(fields.get(`tag-${index}-x`) ?? "");
    const y = String(fields.get(`tag-${index}-y`) ?? "");
    const slide = String(fields.get(`tag-${index}-slide`) ?? "");
    const position = {
      ...(x === "" ? {} : { x: Number(x) }),
      ...(y === "" ? {} : { y: Number(y) }),
      ...(slide === "" ? {} : { mediaIndex: Number(slide) - 1 })
    };
    if (value === "product") productTags.push({ productId: target, ...position });
    else userTags.push({ username: target.replace(/^@/, ""), ...position });
  });
  return {
    ...(userTags.length ? { userTags } : {}),
    ...(productTags.length ? { productTags } : {})
  };
}

export function InstagramPublishingTags({ carousel, fieldClass }: { carousel: boolean; fieldClass: string }) {
  const [kinds, setKinds] = useState<("user" | "product")[]>([]);
  return <details>
    <summary className="cursor-pointer">Tag people and products</summary>
    <p className="my-2 text-sm">Use values from 0 to 1 for photo positions. Product IDs come from your connected Instagram catalog.</p>
    <div className="space-y-2">
      {kinds.map((kind, index) => <fieldset key={index} className="rounded-xl border border-white/15 p-3">
        <legend>Tag {index + 1}</legend>
        <label className="block"><span>Tag type</span>
          <select className={fieldClass} name="tag-kind" value={kind} onChange={(event) => {
            const type = event.target.value === "product" ? "product" : "user";
            setKinds(previous => previous.map((entry, current) => current === index ? type : entry));
          }}>
            <option value="user">Person</option><option value="product">Product</option>
          </select>
        </label>
        <label className="block"><span>{kind === "user" ? "Tagged username" : "Catalog product ID"}</span>
          <input key={kind} name={`tag-${index}-target`} className={fieldClass} required
            pattern={kind === "user" ? "@?[A-Za-z0-9._]{1,30}" : "[0-9]+"} />
        </label>
        {carousel && <label className="block"><span>Carousel slide</span>
          <input name={`tag-${index}-slide`} className={fieldClass} type="number" min="1" max="10" defaultValue="1" required />
        </label>}
        <div className="grid gap-2 sm:grid-cols-2">
          <label><span>Horizontal position</span>
            <input name={`tag-${index}-x`} className={fieldClass} type="number" min="0" max="1" step="any" />
          </label>
          <label><span>Vertical position</span>
            <input name={`tag-${index}-y`} className={fieldClass} type="number" min="0" max="1" step="any" />
          </label>
        </div>
      </fieldset>)}
      <button type="button" className="mr-3 underline" onClick={() => setKinds(previous => [...previous, "user"])}>Add tag</button>
      {kinds.length > 0 && <button type="button" className="underline" onClick={() => setKinds(previous => previous.slice(0, -1))}>
        Remove last tag
      </button>}
    </div>
  </details>;
}
