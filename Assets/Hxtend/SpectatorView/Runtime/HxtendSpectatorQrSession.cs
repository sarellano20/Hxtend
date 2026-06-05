using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hxtend.SpectatorView
{
    public sealed class HxtendSpectatorQrSession
    {
        public string host;
        public int port = 54545;
        public string session;
        public float markerSizeMeters = 0.16f;

        public string ToPayload()
        {
            return "hxtend-spectator://join"
                + "?host=" + Uri.EscapeDataString(host ?? string.Empty)
                + "&port=" + port
                + "&session=" + Uri.EscapeDataString(session ?? string.Empty)
                + "&markerSize=" + markerSizeMeters.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        public static bool TryParse(string payload, out HxtendSpectatorQrSession session)
        {
            session = null;

            if (string.IsNullOrWhiteSpace(payload))
                return false;

            payload = payload.Trim();
            if (!payload.StartsWith("hxtend-spectator://join", StringComparison.OrdinalIgnoreCase))
                return false;

            int queryIndex = payload.IndexOf('?');
            if (queryIndex < 0 || queryIndex >= payload.Length - 1)
                return false;

            Dictionary<string, string> values = ParseQuery(payload.Substring(queryIndex + 1));
            session = new HxtendSpectatorQrSession();
            values.TryGetValue("host", out session.host);
            values.TryGetValue("session", out session.session);

            string portText;
            if (values.TryGetValue("port", out portText))
                int.TryParse(portText, out session.port);

            string markerSizeText;
            if (values.TryGetValue("markerSize", out markerSizeText))
                float.TryParse(markerSizeText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out session.markerSizeMeters);

            return !string.IsNullOrWhiteSpace(session.host) && session.port > 0;
        }

        private static Dictionary<string, string> ParseQuery(string query)
        {
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string[] pairs = query.Split('&');

            for (int i = 0; i < pairs.Length; i++)
            {
                string pair = pairs[i];
                if (string.IsNullOrEmpty(pair))
                    continue;

                int equals = pair.IndexOf('=');
                string key = equals >= 0 ? pair.Substring(0, equals) : pair;
                string value = equals >= 0 ? pair.Substring(equals + 1) : string.Empty;
                values[Uri.UnescapeDataString(key)] = Uri.UnescapeDataString(value);
            }

            return values;
        }
    }
}
