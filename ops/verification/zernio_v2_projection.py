#!/usr/bin/env python3
"""Generate and verify Vitreum's complete typed Zernio Instagram response projection.

The operation manifest is human-reviewed provider truth. This tool never broadens scope by
itself. It fetches the current live OpenAPI, validates every included operation, walks every
successful response schema reachable from those operations, and deterministically emits:

* backend/src/Vitreum.Social/ZernioProviderModels.Generated.cs
* research/p1-04-5-zernio-completeness/ZERNIO_FULL_PROJECTION_COVERAGE.json

Normal mode is verification-only. --write updates the generated outputs from the current live
schema after the manifest has been reviewed. Global OpenAPI version/hash churn does not fail
verification when the selected operation schemas are unchanged.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import keyword
import re
import sys
import urllib.request
from dataclasses import dataclass
from pathlib import Path
from typing import Any

MANIFEST = Path("research/p1-04-5-zernio-completeness/zernio_instagram_operation_manifest.json")
GENERATED = Path("backend/src/Vitreum.Social/ZernioProviderModels.Generated.cs")
COVERAGE = Path("research/p1-04-5-zernio-completeness/ZERNIO_FULL_PROJECTION_COVERAGE.json")
HTTP_METHODS = {"get", "post", "put", "patch", "delete", "head", "options"}
NULL_SCHEMA = {"type": "null"}


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--manifest", type=Path, default=MANIFEST)
    parser.add_argument("--generated", type=Path, default=GENERATED)
    parser.add_argument("--coverage", type=Path, default=COVERAGE)
    parser.add_argument("--write", action="store_true")
    parser.add_argument("--timeout", type=float, default=30.0)
    return parser.parse_args()


DOCUMENTATION_ONLY_KEYS = {"description", "example", "examples", "title", "summary"}


def canonical(value: Any) -> str:
    return json.dumps(value, sort_keys=True, separators=(",", ":"), ensure_ascii=False)


def semantic(value: Any) -> Any:
    if isinstance(value, dict):
        return {
            key: semantic(child)
            for key, child in value.items()
            if key not in DOCUMENTATION_ONLY_KEYS
        }
    if isinstance(value, list):
        return [semantic(child) for child in value]
    return value


def sha(value: Any) -> str:
    return hashlib.sha256(canonical(semantic(value)).encode("utf-8")).hexdigest()


def fetch_json(url: str, timeout: float) -> tuple[bytes, dict[str, Any]]:
    req = urllib.request.Request(url, headers={"User-Agent": "Vitreum-P1-04.5-projection/1.0"})
    with urllib.request.urlopen(req, timeout=timeout) as response:
        raw = response.read()
    value = json.loads(raw)
    if not isinstance(value, dict):
        raise ValueError("OpenAPI root must be an object")
    return raw, value


def pascal(value: str) -> str:
    value = re.sub(r"([a-z0-9])([A-Z])", r"\1 \2", value)
    chunks = re.findall(r"[A-Za-z0-9]+", value)
    result = "".join(x[:1].upper() + x[1:] for x in chunks) or "Value"
    if result[0].isdigit():
        result = "N" + result
    if keyword.iskeyword(result.lower()):
        result += "Value"
    return result


def prop_name(value: str) -> str:
    return pascal(value)


def cs_string(value: str) -> str:
    return json.dumps(value, ensure_ascii=False)


def nullable_type(type_name: str) -> str:
    if type_name.endswith("?"):
        return type_name
    if type_name in {"long", "decimal", "double", "bool", "DateOnly", "DateTimeOffset"}:
        return type_name + "?"
    if type_name.startswith("InstagramProvider") and type_name.endswith("Value"):
        return type_name + "?"
    return type_name + "?"


@dataclass(frozen=True)
class TypeRef:
    name: str
    value_type: bool = False
    raw_fallback: bool = False


class Generator:
    def __init__(self, spec: dict[str, Any], manifest: dict[str, Any]) -> None:
        self.spec = spec
        self.manifest = manifest
        self.components: dict[str, Any] = spec.get("components", {}).get("schemas", {})
        self.operation_index: dict[str, tuple[str, str, dict[str, Any]]] = {}
        self.object_defs: dict[str, dict[str, Any]] = {}
        self.object_fingerprints: dict[str, str] = {}
        self.enum_defs: dict[str, list[str]] = {}
        self.enum_fingerprints: dict[str, str] = {}
        self.union_defs: dict[str, dict[str, Any]] = {}
        self.union_fingerprints: dict[str, str] = {}
        self.component_types: dict[str, str] = {}
        self.component_nullable: set[str] = set()
        self.coverage_fields: list[dict[str, Any]] = []
        self.raw_fallbacks: list[dict[str, str]] = []
        self.operation_descriptors: dict[str, dict[str, Any]] = {}
        self._build_operation_index()

    def _build_operation_index(self) -> None:
        paths = self.spec.get("paths")
        if not isinstance(paths, dict):
            raise ValueError("OpenAPI paths missing")
        for path, path_item in paths.items():
            if not isinstance(path_item, dict):
                continue
            for method, operation in path_item.items():
                if method.lower() not in HTTP_METHODS or not isinstance(operation, dict):
                    continue
                oid = operation.get("operationId")
                if isinstance(oid, str) and oid:
                    if oid in self.operation_index:
                        raise ValueError(f"duplicate live operationId {oid}")
                    self.operation_index[oid] = (method.upper(), path, operation)

    def schema_closure_sha(self, schema: dict[str, Any] | None) -> str | None:
        if schema is None:
            return None

        reachable: dict[str, Any] = {}

        def walk(value: Any) -> None:
            if isinstance(value, dict):
                ref = value.get("$ref")
                if isinstance(ref, str) and ref.startswith("#/components/schemas/"):
                    component_name = ref.split("/")[-1]
                    if component_name not in reachable:
                        component = self.components.get(component_name)
                        if not isinstance(component, dict):
                            raise ValueError(
                                f"schema closure references missing component {component_name}"
                            )
                        reachable[component_name] = component
                        walk(component)
                for child in value.values():
                    walk(child)
            elif isinstance(value, list):
                for child in value:
                    walk(child)

        walk(schema)
        closure = {
            "root": schema,
            "components": {
                name: reachable[name]
                for name in sorted(reachable)
            },
        }
        return sha(closure)

    def unique_name(self, proposed: str, schema: dict[str, Any], fingerprints: dict[str, str]) -> str:
        fingerprint = sha(schema)
        existing = fingerprints.get(proposed)
        if existing is None or existing == fingerprint:
            fingerprints[proposed] = fingerprint
            return proposed
        name = proposed + fingerprint[:8].upper()
        while name in fingerprints and fingerprints[name] != fingerprint:
            name += "X"
        fingerprints[name] = fingerprint
        return name

    def component_type(self, component_name: str) -> str:
        existing = self.component_types.get(component_name)
        if existing:
            return existing
        schema = self.components.get(component_name)
        if not isinstance(schema, dict):
            raise ValueError(f"missing component schema {component_name}")

        proposed = "InstagramProvider" + pascal(component_name)
        source_path = f"#/components/schemas/{component_name}"

        # Component refs can themselves be nullable in OpenAPI 3.1. Generate the concrete
        # non-null contract once and remember that every $ref to this component is nullable.
        effective_schema = schema
        union_key = (
            "oneOf"
            if isinstance(schema.get("oneOf"), list)
            else "anyOf"
            if isinstance(schema.get("anyOf"), list)
            else None
        )
        if union_key:
            variants = list(schema[union_key])
            non_null = [
                v for v in variants if isinstance(v, dict) and v.get("type") != "null"
            ]
            if len(non_null) == 1 and len(non_null) != len(variants):
                self.component_nullable.add(component_name)
                effective_schema = non_null[0]
                union_key = None

        # Publish before resolving children so recursive refs are safe.
        self.component_types[component_name] = proposed
        if union_key:
            resolved = self.ensure_union(proposed, effective_schema, source_path)
        elif effective_schema.get("type") == "object" or isinstance(
            effective_schema.get("properties"), dict
        ):
            resolved = self.ensure_object(proposed, effective_schema, source_path)
        else:
            # Request schemas also reference primitive/enum/array components. Resolve those
            # through the same typed machinery instead of forcing every component to be an object.
            resolved = self.resolve_type(
                effective_schema,
                proposed,
                source_path,
                required=True,
            )
        self.component_types[component_name] = resolved.name
        return resolved.name

    def ensure_enum(self, proposed: str, schema: dict[str, Any]) -> TypeRef:
        values = schema.get("enum")
        if not isinstance(values, list) or not all(isinstance(v, str) for v in values):
            raise ValueError(f"open enum {proposed} must contain only string values")
        name = self.unique_name(proposed, schema, self.enum_fingerprints)
        self.enum_defs.setdefault(name, list(values))
        return TypeRef(name, value_type=True)

    def ensure_object(self, proposed: str, schema: dict[str, Any], source_path: str) -> TypeRef:
        name = self.unique_name(proposed, schema, self.object_fingerprints)
        if name not in self.object_defs:
            self.object_defs[name] = {"schema": schema, "sourcePath": source_path}
            # Resolve eagerly so nested types are registered deterministically.
            self.resolve_object_properties(name, schema, source_path)
        return TypeRef(name)

    def ensure_union(self, proposed: str, schema: dict[str, Any], source_path: str) -> TypeRef:
        name = self.unique_name(proposed, schema, self.union_fingerprints)
        if name not in self.union_defs:
            variants = schema.get("oneOf") or schema.get("anyOf")
            if not isinstance(variants, list) or not variants:
                raise ValueError(f"union {name} has no variants")
            resolved: list[dict[str, Any]] = []
            for index, variant in enumerate(variants):
                if not isinstance(variant, dict):
                    raise ValueError(f"union {name} variant {index} is not a schema")
                tref = self.resolve_type(
                    variant,
                    f"{name}Option{index + 1}",
                    f"{source_path}/variant/{index}",
                    required=True,
                )
                resolved.append(
                    {
                        "type": tref.name,
                        "valueType": tref.value_type,
                        "schema": variant,
                        "option": f"Option{index + 1}",
                    }
                )
            self.union_defs[name] = {
                "schema": schema,
                "sourcePath": source_path,
                "variants": resolved,
                "discriminator": schema.get("discriminator"),
            }
        return TypeRef(name)

    def resolve_type(
        self,
        schema: dict[str, Any],
        proposed: str,
        source_path: str,
        *,
        required: bool,
    ) -> TypeRef:
        if "$ref" in schema:
            component_name = str(schema["$ref"]).split("/")[-1]
            component = self.component_type(component_name)
            if component_name in self.component_nullable:
                return TypeRef(nullable_type(component))
            return TypeRef(component)

        # OpenAPI 3.1 permits JSON Schema type arrays, most commonly ["string", "null"].
        declared_types = schema.get("type")
        if isinstance(declared_types, list):
            non_null_types = [x for x in declared_types if isinstance(x, str) and x != "null"]
            has_null_type = "null" in declared_types
            if len(non_null_types) == 1:
                normalized = dict(schema)
                normalized["type"] = non_null_types[0]
                inner = self.resolve_type(
                    normalized, proposed, source_path + "/type", required=required
                )
                return (
                    TypeRef(nullable_type(inner.name), inner.value_type, inner.raw_fallback)
                    if has_null_type
                    else inner
                )
            if non_null_types:
                variants = []
                for declared in non_null_types:
                    normalized = dict(schema)
                    normalized["type"] = declared
                    variants.append(normalized)
                union_schema = {k: v for k, v in schema.items() if k != "type"}
                union_schema["anyOf"] = variants
                inner = self.ensure_union(proposed + "TypeUnion", union_schema, source_path + "/type")
                return (
                    TypeRef(nullable_type(inner.name), inner.value_type, inner.raw_fallback)
                    if has_null_type
                    else inner
                )

        union_key = "oneOf" if isinstance(schema.get("oneOf"), list) else "anyOf" if isinstance(schema.get("anyOf"), list) else None
        if union_key:
            variants = list(schema[union_key])
            non_null = [v for v in variants if isinstance(v, dict) and v.get("type") != "null"]
            has_null = len(non_null) != len(variants)
            if len(non_null) == 1:
                inner = self.resolve_type(
                    non_null[0], proposed, source_path + "/nullable", required=required
                )
                return TypeRef(nullable_type(inner.name), inner.value_type, inner.raw_fallback) if has_null else inner

            # OpenAPI occasionally expresses the same primitive with different numeric constraints.
            primitive_types = {
                v.get("type")
                for v in non_null
                if isinstance(v, dict) and isinstance(v.get("type"), str)
            }
            if len(primitive_types) == 1 and primitive_types <= {"string", "number", "integer", "boolean"}:
                representative = dict(non_null[0])
                if representative.get("type") == "string":
                    enum_values: list[str] = []
                    all_enum = True
                    for variant in non_null:
                        vals = variant.get("enum")
                        if not isinstance(vals, list) or not all(isinstance(x, str) for x in vals):
                            all_enum = False
                            break
                        enum_values.extend(vals)
                    if all_enum:
                        representative["enum"] = sorted(set(enum_values))
                inner = self.resolve_type(representative, proposed, source_path + "/merged", required=required)
                return TypeRef(nullable_type(inner.name), inner.value_type, inner.raw_fallback) if has_null else inner

            union_schema = dict(schema)
            union_schema[union_key] = non_null
            tref = self.ensure_union(proposed + "Union", union_schema, source_path)
            return TypeRef(nullable_type(tref.name), tref.value_type, tref.raw_fallback) if has_null else tref

        schema_type = schema.get("type")
        if schema_type == "string":
            if isinstance(schema.get("enum"), list):
                return self.ensure_enum(proposed + "Value", schema)
            fmt = schema.get("format")
            if fmt == "date-time":
                return TypeRef("DateTimeOffset", value_type=True)
            if fmt == "date":
                return TypeRef("DateOnly", value_type=True)
            return TypeRef("string")
        if schema_type == "integer":
            return TypeRef("long", value_type=True)
        if schema_type == "number":
            return TypeRef("decimal", value_type=True)
        if schema_type == "boolean":
            return TypeRef("bool", value_type=True)
        if schema_type == "array":
            items = schema.get("items")
            if not isinstance(items, dict):
                self.raw_fallbacks.append({"path": source_path, "reason": "array has no item schema"})
                return TypeRef("List<JsonElement>", raw_fallback=True)
            item = self.resolve_type(items, proposed + "Item", source_path + "/items", required=True)
            return TypeRef(f"List<{item.name}>", raw_fallback=item.raw_fallback)
        if schema_type == "object" or isinstance(schema.get("properties"), dict):
            props = schema.get("properties")
            additional = schema.get("additionalProperties")
            if (not props) and isinstance(additional, dict):
                value = self.resolve_type(
                    additional, proposed + "Value", source_path + "/additionalProperties", required=True
                )
                return TypeRef(f"Dictionary<string, {value.name}>", raw_fallback=value.raw_fallback)
            if (not props) and additional is True:
                return TypeRef("Dictionary<string, JsonElement>")
            return self.ensure_object(proposed, schema, source_path)

        # Empty schemas are intentionally open/provider-defined. Preserve them as typed opaque evidence.
        if schema == {} or set(schema.keys()) <= {"description", "title", "default", "examples"}:
            self.raw_fallbacks.append({"path": source_path, "reason": "provider schema is unconstrained"})
            return TypeRef("JsonElement", value_type=True, raw_fallback=True)

        self.raw_fallbacks.append(
            {"path": source_path, "reason": f"unsupported schema shape {sorted(schema.keys())}"}
        )
        return TypeRef("JsonElement", value_type=True, raw_fallback=True)

    def resolve_object_properties(self, type_name: str, schema: dict[str, Any], source_path: str) -> None:
        properties = schema.get("properties") or {}
        if not isinstance(properties, dict):
            return
        required_names = set(schema.get("required") or [])
        used_cs: set[str] = set()
        rows: list[dict[str, Any]] = []
        for json_name, prop_schema in properties.items():
            if not isinstance(json_name, str) or not isinstance(prop_schema, dict):
                continue
            cs_name = prop_name(json_name)
            base_name = cs_name
            suffix = 2
            while cs_name in used_cs:
                cs_name = f"{base_name}{suffix}"
                suffix += 1
            used_cs.add(cs_name)
            is_required = json_name in required_names
            tref = self.resolve_type(
                prop_schema,
                type_name + cs_name,
                f"{source_path}/properties/{json_name}",
                required=is_required,
            )
            cs_type = tref.name if is_required else nullable_type(tref.name)
            rows.append(
                {
                    "jsonName": json_name,
                    "property": cs_name,
                    "type": cs_type,
                    "required": is_required,
                    "valueType": tref.value_type,
                    "rawFallback": tref.raw_fallback,
                }
            )
            self.coverage_fields.append(
                {
                    "sourceSchema": source_path,
                    "jsonField": json_name,
                    "vitreumType": type_name,
                    "vitreumProperty": cs_name,
                    "csharpType": cs_type,
                    "required": is_required,
                    "schemaSha256": sha(prop_schema),
                    "schemaClosureSha256": self.schema_closure_sha(prop_schema),
                    "rawFallback": tref.raw_fallback,
                }
            )
        self.object_defs[type_name]["properties"] = rows

    def successful_response_schema(self, operation_id: str) -> dict[str, Any]:
        _, _, operation = self.operation_index[operation_id]
        schemas: list[dict[str, Any]] = []
        for status, response in (operation.get("responses") or {}).items():
            if not str(status).startswith("2") or not isinstance(response, dict):
                continue
            for content in (response.get("content") or {}).values():
                if isinstance(content, dict) and isinstance(content.get("schema"), dict):
                    schemas.append(content["schema"])
        if not schemas:
            # A typed empty object keeps the response consumable and extension-safe.
            return {"type": "object", "properties": {}, "additionalProperties": False}
        unique: dict[str, dict[str, Any]] = {canonical(x): x for x in schemas}
        if len(unique) == 1:
            return next(iter(unique.values()))
        # Different successful status schemas are represented as an explicit union.
        return {"anyOf": list(unique.values())}

    def data_item_schema(self, root: dict[str, Any]) -> dict[str, Any] | None:
        # Lists can be a root array or an object containing a top-level data array.
        if "$ref" in root:
            resolved = self.components.get(str(root["$ref"]).split("/")[-1])
            if isinstance(resolved, dict):
                return self.data_item_schema(resolved)
            return None
        if root.get("type") == "array" and isinstance(root.get("items"), dict):
            return root["items"]
        if "anyOf" in root or "oneOf" in root:
            return None
        props = root.get("properties")
        if not isinstance(props, dict):
            return None
        data = props.get("data")
        if not isinstance(data, dict):
            return None
        if data.get("type") == "array" and isinstance(data.get("items"), dict):
            return data["items"]
        return None

    @staticmethod
    def request_body_schema(operation: dict[str, Any]) -> dict[str, Any] | None:
        request_body = operation.get("requestBody")
        if not isinstance(request_body, dict):
            return None
        schemas: list[dict[str, Any]] = []
        for content in (request_body.get("content") or {}).values():
            if isinstance(content, dict) and isinstance(content.get("schema"), dict):
                schemas.append(content["schema"])
        if not schemas:
            return None
        unique: dict[str, dict[str, Any]] = {canonical(x): x for x in schemas}
        if len(unique) == 1:
            return next(iter(unique.values()))
        return {"anyOf": list(unique.values())}

    def prepare_operations(self) -> None:
        entries = self.manifest.get("operations")
        if not isinstance(entries, list):
            raise ValueError("manifest operations missing")
        for entry in entries:
            if not isinstance(entry, dict):
                raise ValueError("manifest operation must be object")
            oid = entry.get("operationId")
            expected_method = entry.get("method")
            expected_path = entry.get("path")
            if not all(isinstance(x, str) and x for x in (oid, expected_method, expected_path)):
                raise ValueError("manifest operation has invalid identity")
            live = self.operation_index.get(oid)
            if live is None:
                raise ValueError(f"manifest operation missing live: {oid}")
            method, path, operation = live
            if method != expected_method.upper() or path != expected_path:
                raise ValueError(
                    f"operation contract changed {oid}: manifest={expected_method} {expected_path}, live={method} {path}"
                )

            request_schema = self.request_body_schema(operation)
            request_type: TypeRef | None = None
            if request_schema is not None:
                request_type = self.resolve_type(
                    request_schema,
                    "InstagramProvider" + pascal(oid) + "Request",
                    f"#/operations/{oid}/request",
                    required=True,
                )

            root_schema = self.successful_response_schema(oid)
            root_type = self.resolve_type(
                root_schema,
                "InstagramProvider" + pascal(oid) + "Response",
                f"#/operations/{oid}/response",
                required=True,
            )
            item_schema = self.data_item_schema(root_schema)
            item_type: TypeRef | None = None
            if item_schema is not None:
                item_type = self.resolve_type(
                    item_schema,
                    "InstagramProvider" + pascal(oid) + "Item",
                    f"#/operations/{oid}/response/data/items",
                    required=True,
                )
            else:
                item_type = root_type
            self.operation_descriptors[oid] = {
                "method": method,
                "path": path,
                "requestBodyType": request_type.name if request_type else None,
                "requestBodySchemaSha256": sha(request_schema) if request_schema is not None else None,
                "requestBodySchemaClosureSha256": self.schema_closure_sha(request_schema),
                "responseType": root_type.name,
                "itemType": item_type.name if item_type else None,
                "responseSchemaSha256": sha(root_schema),
                "responseSchemaClosureSha256": self.schema_closure_sha(root_schema),
                "itemSchemaSha256": sha(item_schema) if item_schema is not None else None,
                "itemSchemaClosureSha256": self.schema_closure_sha(item_schema),
            }

    def emit_enum(self, name: str, values: list[str]) -> list[str]:
        lines = [
            f"[JsonConverter(typeof(InstagramProviderOpenEnumConverter<{name}>))]",
            f"public readonly record struct {name}(string Value) : IInstagramProviderOpenValue<{name}>",
            "{",
            f"    public static {name} From(string value) => new(value);",
        ]
        used: set[str] = set()
        for value in values:
            member = pascal(value)
            if member in used:
                member += hashlib.sha256(value.encode()).hexdigest()[:6].upper()
            used.add(member)
            lines.append(f"    public static readonly {name} {member} = new({cs_string(value)});")
        lines.append("}")
        return lines

    def emit_object(self, name: str, definition: dict[str, Any]) -> list[str]:
        lines = [f"public sealed class {name} : InstagramProviderObject", "{"]
        props = definition.get("properties") or []
        for row in props:
            lines.append(f"    [JsonPropertyName({cs_string(row['jsonName'])})]")
            if row["required"]:
                lines.append("    [JsonRequired]")
            default = ""
            if row["required"] and not row["type"].endswith("?") and not row["valueType"]:
                default = " = default!;"
            lines.append(f"    public {row['type']} {row['property']} {{ get; init; }}{default}")
            lines.append("")
        lines.append("}")
        return lines

    def variant_kind(self, schema: dict[str, Any]) -> str:
        if "$ref" in schema:
            resolved = self.components.get(str(schema["$ref"]).split("/")[-1], {})
            if isinstance(resolved, dict):
                return self.variant_kind(resolved)
            return "object"
        if schema.get("type") == "string":
            return "string"
        if schema.get("type") in {"integer", "number"}:
            return "number"
        if schema.get("type") == "boolean":
            return "boolean"
        if schema.get("type") == "array":
            return "array"
        return "object"

    def emit_union(self, name: str, definition: dict[str, Any]) -> list[str]:
        variants = definition["variants"]
        lines = [
            f"[JsonConverter(typeof({name}JsonConverter))]",
            f"public sealed class {name} : IInstagramProviderPayload",
            "{",
        ]
        for variant in variants:
            t = nullable_type(variant["type"])
            lines.append(f"    public {t} {variant['option']} {{ get; private init; }}")
        if name == "InstagramProviderJob":
            # Provider union order evolves independently of each job's semantic type.
            for variant in variants:
                alias = variant["type"].removeprefix("InstagramProvider")
                lines.append("    [JsonIgnore]")
                lines.append(f"    public {variant['type']}? {alias} => {variant['option']};")
        lines.append("    public JsonElement? Unknown { get; private init; }")
        lines.append("")
        for variant in variants:
            lines.append(
                f"    internal static {name} From{variant['option']}({variant['type']} value) => "
                f"new() {{ {variant['option']} = value }};"
            )
        lines.append(f"    internal static {name} FromUnknown(JsonElement value) => new() {{ Unknown = value }};")
        lines.append("}")
        lines.append("")
        lines.append(f"internal sealed class {name}JsonConverter : JsonConverter<{name}>")
        lines.append("{")
        lines.append(
            f"    public override {name} Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)"
        )
        lines.append("    {")
        lines.append("        using var document = JsonDocument.ParseValue(ref reader);")
        lines.append("        var evidence = document.RootElement.Clone();")
        discriminator = definition.get("discriminator")
        if isinstance(discriminator, dict) and isinstance(discriminator.get("propertyName"), str):
            prop = discriminator["propertyName"]
            mapping = discriminator.get("mapping")
            if isinstance(mapping, dict):
                lines.append(
                    f"        if (evidence.ValueKind == JsonValueKind.Object && evidence.TryGetProperty({cs_string(prop)}, out var discriminator) && discriminator.ValueKind == JsonValueKind.String)"
                )
                lines.append("        {")
                lines.append("            switch (discriminator.GetString())")
                lines.append("            {")
                for disc_value, ref in mapping.items():
                    if not isinstance(ref, str):
                        continue
                    component = ref.split("/")[-1]
                    target_type = self.component_type(component)
                    match = next(
                        (v for v in variants if v["type"].rstrip("?") == target_type),
                        None,
                    )
                    if match:
                        lines.append(f"                case {cs_string(str(disc_value))}:")
                        lines.append(
                            f"                    return {name}.From{match['option']}(JsonSerializer.Deserialize<{target_type}>(evidence.GetRawText(), options) ?? throw new JsonException());"
                        )
                lines.append("            }")
                lines.append("        }")
        for variant in variants:
            kind = self.variant_kind(variant["schema"])
            gate = {
                "string": "JsonValueKind.String",
                "number": "JsonValueKind.Number",
                "boolean": "JsonValueKind.True or JsonValueKind.False",
                "array": "JsonValueKind.Array",
                "object": "JsonValueKind.Object",
            }[kind]
            lines.append(f"        if (evidence.ValueKind is {gate})")
            lines.append("        {")
            lines.append("            try")
            lines.append("            {")
            lines.append(
                f"                var value = JsonSerializer.Deserialize<{variant['type']}>(evidence.GetRawText(), options);"
            )
            if variant["valueType"]:
                lines.append(f"                return {name}.From{variant['option']}(value);")
            else:
                lines.append(
                    f"                if (value is not null) return {name}.From{variant['option']}(value);"
                )
            lines.append("            }")
            lines.append("            catch (JsonException) { }")
            lines.append("        }")
        lines.append(f"        return {name}.FromUnknown(evidence);")
        lines.append("    }")
        lines.append("")
        lines.append(f"    public override void Write(Utf8JsonWriter writer, {name} value, JsonSerializerOptions options)")
        lines.append("    {")
        for variant in variants:
            lines.append(f"        if (value.{variant['option']} is {{ }} {variant['option'].lower()})")
            lines.append("        {")
            lines.append(f"            JsonSerializer.Serialize(writer, {variant['option'].lower()}, options);")
            lines.append("            return;")
            lines.append("        }")
        lines.append("        if (value.Unknown is { } unknown)")
        lines.append("        {")
        lines.append("            unknown.WriteTo(writer);")
        lines.append("            return;")
        lines.append("        }")
        lines.append(f"        throw new JsonException({cs_string(name + ' has no value.')});")
        lines.append("    }")
        lines.append("}")
        return lines

    def emit_registry(self) -> list[str]:
        lines = [
            "internal sealed record InstagramProviderResponseDescriptor(Type ResponseType, Type ItemType);",
            "",
            "internal static class InstagramProviderResponseRegistry",
            "{",
            "    private static readonly IReadOnlyDictionary<string, InstagramProviderResponseDescriptor> Descriptors =",
            "        new Dictionary<string, InstagramProviderResponseDescriptor>(StringComparer.Ordinal)",
            "        {",
        ]
        for oid, desc in sorted(self.operation_descriptors.items()):
            lines.append(
                f"            [{cs_string(oid)}] = new(typeof({desc['responseType']}), typeof({desc['itemType']})),"
            )
        lines.extend(
            [
                "        };",
                "",
                "    internal static IInstagramProviderPayload DeserializeResponse(string operationId, JsonElement evidence) =>",
                "        Deserialize(operationId, evidence, Descriptors[operationId].ResponseType);",
                "",
                "    internal static IInstagramProviderPayload DeserializeItem(string operationId, JsonElement evidence) =>",
                "        Deserialize(operationId, evidence, Descriptors[operationId].ItemType);",
                "",
                "    internal static Type ResponseType(string operationId) => Descriptors[operationId].ResponseType;",
                "    internal static Type ItemType(string operationId) => Descriptors[operationId].ItemType;",
                "",
                "    private static IInstagramProviderPayload Deserialize(string operationId, JsonElement evidence, Type type)",
                "    {",
                "        var json = evidence.ValueKind == JsonValueKind.Undefined ? \"{}\" : evidence.GetRawText();",
                "        var value = JsonSerializer.Deserialize(json, type, ZernioV2Client.JsonOptions);",
                "        return value as IInstagramProviderPayload",
                '            ?? throw new JsonException($"Operation {operationId} did not deserialize to an Instagram provider payload.");',
                "    }",
                "}",
            ]
        )
        return lines

    def csharp(self) -> str:
        self.prepare_operations()
        lines = [
            "// <auto-generated />",
            "// Generated by ops/verification/zernio_v2_projection.py from the reviewed P1-04.5 manifest.",
            "#nullable enable",
            "using System.Text.Json;",
            "using System.Text.Json.Serialization;",
            "",
            "namespace Vitreum.Social;",
            "",
        ]
        # Resolution can register more definitions while emitting discriminated unions. Stabilize first.
        while True:
            before = (len(self.object_defs), len(self.enum_defs), len(self.union_defs))
            for name, definition in list(self.union_defs.items()):
                discriminator = definition.get("discriminator")
                if isinstance(discriminator, dict):
                    for ref in (discriminator.get("mapping") or {}).values():
                        if isinstance(ref, str) and ref.startswith("#/components/schemas/"):
                            self.component_type(ref.split("/")[-1])
            after = (len(self.object_defs), len(self.enum_defs), len(self.union_defs))
            if after == before:
                break
        for name in sorted(self.enum_defs):
            lines.extend(self.emit_enum(name, self.enum_defs[name]))
            lines.append("")
        for name in sorted(self.object_defs):
            lines.extend(self.emit_object(name, self.object_defs[name]))
            lines.append("")
        for name in sorted(self.union_defs):
            lines.extend(self.emit_union(name, self.union_defs[name]))
            lines.append("")
        lines.extend(self.emit_registry())
        return "\n".join(lines).rstrip() + "\n"

    def coverage(self, generated_text: str) -> dict[str, Any]:
        pinned = self.manifest.get("openapi") or {}
        return {
            "schemaVersion": 2,
            "authority": {
                "url": pinned.get("url"),
                "apiVersion": pinned.get("apiVersion"),
                "server": pinned.get("server"),
                "sha256": pinned.get("sha256"),
            },
            "includedOperationCount": len(self.operation_descriptors),
            "generatedModelCount": {
                "objects": len(self.object_defs),
                "openEnums": len(self.enum_defs),
                "unions": len(self.union_defs),
            },
            "unknownFieldPreservation": {
                "objects": "JsonExtensionData on InstagramProviderObject retains only fields unknown to the pinned typed schema",
                "unions": "recognized variants are typed-only; raw JsonElement is retained only when no reviewed union variant matches",
                "response": "one complete typed operation response is returned; no duplicate full raw response is carried in the consumer contract",
            },
            "rawFallbacks": sorted(self.raw_fallbacks, key=lambda x: (x["path"], x["reason"])),
            "operations": [
                {"operationId": oid, **desc}
                for oid, desc in sorted(self.operation_descriptors.items())
            ],
            "fields": sorted(
                self.coverage_fields,
                key=lambda x: (x["sourceSchema"], x["jsonField"], x["vitreumType"]),
            ),
            "generatedSourceSha256": hashlib.sha256(generated_text.encode("utf-8")).hexdigest(),
            "selectedSchemaAggregateSha256": hashlib.sha256(
                "".join(
                    f"{oid}:{desc['requestBodySchemaClosureSha256'] or '-'}:{desc['responseSchemaClosureSha256']}\n"
                    for oid, desc in sorted(self.operation_descriptors.items())
                ).encode("utf-8")
            ).hexdigest(),
        }


def candidate_operation(operation_id: str, path: str, operation: dict[str, Any]) -> bool:
    tags = set(operation.get("tags") or [])
    strong = {"Comments", "Mentions", "External posts", "Media", "Posts", "Conversations", "Webhooks"}
    text = " ".join(
        [
            operation_id,
            path,
            str(operation.get("summary") or ""),
            str(operation.get("description") or ""),
        ]
    ).lower()
    if tags & strong:
        return True
    if "instagram" in text:
        return True
    if "Automations" in tags and any(x in text for x in ("comment", "conversation", "message", "instagram")):
        return True
    return False


def verify_classification(spec: dict[str, Any], manifest: dict[str, Any]) -> list[str]:
    included = {
        x.get("operationId")
        for x in manifest.get("operations", [])
        if isinstance(x, dict) and isinstance(x.get("operationId"), str)
    }
    excluded = {
        x.get("operationId")
        for x in manifest.get("excludedOperations", [])
        if isinstance(x, dict) and isinstance(x.get("operationId"), str)
    }
    failures: list[str] = []
    for path, path_item in (spec.get("paths") or {}).items():
        if not isinstance(path_item, dict):
            continue
        for method, operation in path_item.items():
            if method.lower() not in HTTP_METHODS or not isinstance(operation, dict):
                continue
            oid = operation.get("operationId")
            if not isinstance(oid, str):
                continue
            if candidate_operation(oid, path, operation) and oid not in included and oid not in excluded:
                failures.append(oid)
    return sorted(set(failures))


def main() -> int:
    args = parse_args()
    manifest = json.loads(args.manifest.read_text(encoding="utf-8"))
    if not isinstance(manifest, dict):
        raise ValueError("manifest root must be object")
    openapi = manifest.get("openapi")
    if not isinstance(openapi, dict) or not isinstance(openapi.get("url"), str):
        raise ValueError("manifest openapi.url missing")
    raw, spec = fetch_json(openapi["url"], args.timeout)
    unclassified = verify_classification(spec, manifest)
    if unclassified:
        print(
            json.dumps(
                {"status": "unclassified_relevant_operations", "operations": unclassified},
                indent=2,
            )
        )
        return 2

    generator = Generator(spec, manifest)
    generated = generator.csharp()
    coverage = generator.coverage(generated)

    # A constrained OpenAPI field represented by JsonElement is a completeness failure.
    constrained_fallbacks = [
        row
        for row in coverage["rawFallbacks"]
        if row["reason"] != "provider schema is unconstrained"
    ]
    if constrained_fallbacks:
        print(json.dumps({"status": "unsupported_schema_shapes", "items": constrained_fallbacks}, indent=2))
        return 2

    encoded_coverage = json.dumps(coverage, indent=2, ensure_ascii=False) + "\n"
    if args.write:
        args.generated.parent.mkdir(parents=True, exist_ok=True)
        args.coverage.parent.mkdir(parents=True, exist_ok=True)
        args.generated.write_text(generated, encoding="utf-8")
        args.coverage.write_text(encoded_coverage, encoding="utf-8")
        print(
            json.dumps(
                {
                    "status": "written",
                    "liveVersion": spec.get("info", {}).get("version"),
                    "liveSha256": hashlib.sha256(raw).hexdigest(),
                    "operations": len(generator.operation_descriptors),
                    "objects": len(generator.object_defs),
                    "openEnums": len(generator.enum_defs),
                    "unions": len(generator.union_defs),
                    "rawFallbacks": len(coverage["rawFallbacks"]),
                },
                indent=2,
            )
        )
        return 0

    failures: list[str] = []
    if not args.generated.exists() or args.generated.read_text(encoding="utf-8") != generated:
        failures.append(str(args.generated))
    if not args.coverage.exists() or args.coverage.read_text(encoding="utf-8") != encoded_coverage:
        failures.append(str(args.coverage))
    if failures:
        print(
            json.dumps(
                {
                    "status": "projection_drift",
                    "liveVersion": spec.get("info", {}).get("version"),
                    "liveSha256": hashlib.sha256(raw).hexdigest(),
                    "changedOutputs": failures,
                },
                indent=2,
            )
        )
        return 1
    print(
        json.dumps(
            {
                "status": "ok",
                "liveVersion": spec.get("info", {}).get("version"),
                "liveSha256": hashlib.sha256(raw).hexdigest(),
                "selectedSchemaAggregateSha256": coverage["selectedSchemaAggregateSha256"],
                "operations": len(generator.operation_descriptors),
            },
            indent=2,
        )
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())
