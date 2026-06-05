import { buildBrowserHttpUrl } from "../utils/network";

export const Global = {
    get url() {
        return buildBrowserHttpUrl(3001, "/api");
    },
    urlServer: 'http',
    token: '',
};
