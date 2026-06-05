import { buildBrowserHttpUrl, getBrowserHost } from "../utils/network";

export const Parameters = {
  get global() {
    return getBrowserHost();
  },
  get host() {
    return getBrowserHost();
  },
  get url() {
    return buildBrowserHttpUrl(8000);
  },
  get socketUrl() {
    return buildBrowserHttpUrl(8000);
  },
};
