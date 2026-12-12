import { defineSetupPluginEntry } from "openclaw/plugin-sdk/channel-core";
import { hookMyAppWhatsAppPlugin } from "./channel.js";

export default defineSetupPluginEntry(hookMyAppWhatsAppPlugin);
