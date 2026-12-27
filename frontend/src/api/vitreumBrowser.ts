import { api } from "./client";
import { requireData } from "./requireData";

export function getVitreumBrowserStatus() {
  return requireData(
    api.GET("/api/social/vitreum-browser/viewer/status"),
    "Instagram status could not be loaded."
  );
}

export function checkVitreumBrowserStatus() {
  return requireData(
    api.POST("/api/social/vitreum-browser/viewer/check"),
    "Advanced Coaching status could not be checked."
  );
}

type BrandVersion = { brand: string; version: string };
type UserAgentDataDescriptor = {
  brands?: BrandVersion[];
  fullVersionList?: BrandVersion[];
  mobile?: boolean;
  platform?: string;
  platformVersion?: string;
  architecture?: string;
  bitness?: string;
  model?: string;
};
type DeviceDescriptor = {
  userAgent: string;
  userAgentData?: UserAgentDataDescriptor;
  platform?: string;
  languages?: string[];
  screen?: { width: number; height: number };
  viewport?: { width: number; height: number };
  devicePixelRatio?: number;
  orientation?: { type: string; angle: number };
  pointerCoarse?: boolean;
  maxTouchPoints?: number;
};

async function captureDeviceDescriptor(): Promise<DeviceDescriptor | null> {
  if (typeof window === "undefined" || typeof navigator === "undefined") {
    return null;
  }
  const userAgent = typeof navigator.userAgent === "string" ? navigator.userAgent : "";
  if (!userAgent) {
    return null;
  }
  const descriptor: DeviceDescriptor = { userAgent };
  const uaData = (navigator as Navigator & {
    userAgentData?: {
      brands?: BrandVersion[];
      mobile?: boolean;
      platform?: string;
      getHighEntropyValues?: (hints: string[]) => Promise<Record<string, unknown>>;
    };
  }).userAgentData;
  if (uaData) {
    const data: UserAgentDataDescriptor = {};
    const brands = (uaData.brands ?? []).slice(0, 16).map((brand) => ({
      brand: String(brand.brand ?? ""),
      version: String(brand.version ?? ""),
    }));
    if (brands.length > 0) {
      data.brands = brands;
    }
    if (typeof uaData.mobile === "boolean") {
      data.mobile = uaData.mobile;
    }
    if (typeof uaData.platform === "string") {
      data.platform = uaData.platform;
    }
    if (typeof uaData.getHighEntropyValues === "function") {
      try {
        const high = await uaData.getHighEntropyValues([
          "fullVersionList",
          "platformVersion",
          "architecture",
          "bitness",
          "model",
        ]);
        if (Array.isArray(high.fullVersionList)) {
          data.fullVersionList = high.fullVersionList.slice(0, 16).map((brand) => ({
            brand: String((brand as BrandVersion).brand ?? ""),
            version: String((brand as BrandVersion).version ?? ""),
          }));
        }
        if (typeof high.platformVersion === "string") {
          data.platformVersion = high.platformVersion;
        }
        if (typeof high.architecture === "string") {
          data.architecture = high.architecture;
        }
        if (typeof high.bitness === "string") {
          data.bitness = high.bitness;
        }
        if (typeof high.model === "string") {
          data.model = high.model;
        }
      } catch {
        // Without high-entropy hints the server still derives from the available descriptor fields.
      }
    }
    descriptor.userAgentData = data;
  }
  if (typeof navigator.platform === "string") {
    descriptor.platform = navigator.platform;
  }
  if (Array.isArray(navigator.languages)) {
    descriptor.languages = navigator.languages
      .filter((language) => typeof language === "string")
      .slice(0, 8);
  }
  if (typeof screen !== "undefined") {
    const width = Math.round(screen.width);
    const height = Math.round(screen.height);
    if (width > 0 && height > 0) {
      descriptor.screen = { width, height };
    }
  }
  if (window.innerWidth > 0 && window.innerHeight > 0) {
    descriptor.viewport = {
      width: Math.round(window.innerWidth),
      height: Math.round(window.innerHeight),
    };
  }
  if (typeof window.devicePixelRatio === "number" && Number.isFinite(window.devicePixelRatio)) {
    descriptor.devicePixelRatio = window.devicePixelRatio;
  }
  const orientation = window.screen?.orientation;
  if (orientation && typeof orientation.type === "string") {
    descriptor.orientation = {
      type: orientation.type,
      angle: Math.round(orientation.angle),
    };
  }
  if (typeof window.matchMedia === "function") {
    descriptor.pointerCoarse = window.matchMedia("(pointer: coarse)").matches;
  }
  if (typeof navigator.maxTouchPoints === "number") {
    descriptor.maxTouchPoints = navigator.maxTouchPoints;
  }
  return descriptor;
}

export async function startVitreumBrowser() {
  const deviceDescriptor = await captureDeviceDescriptor();
  return requireData(
    api.POST("/api/social/vitreum-browser/viewer/start", {
      body: deviceDescriptor ? { deviceDescriptor } : {},
    }),
    "Instagram sign-in could not be started."
  );
}

export function stopVitreumBrowser() {
  return requireData(
    api.POST("/api/social/vitreum-browser/viewer/stop"),
    "Instagram sign-in could not be closed."
  );
}

export function disconnectVitreumBrowser() {
  return requireData(
    api.POST("/api/social/vitreum-browser/viewer/disconnect"),
    "Advanced Coaching could not be deactivated."
  );
}
