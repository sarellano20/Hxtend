import { buildBrowserHttpUrl, getBrowserHost, getRealtimePort } from "../utils/network";

export const Parameters = {
  get global() {
    return getBrowserHost();
  },
  get host() {
    return getBrowserHost();
  },
  get url() {
    return buildBrowserHttpUrl(getRealtimePort());
  },
  get socketUrl() {
    return buildBrowserHttpUrl(getRealtimePort());
  },
};
