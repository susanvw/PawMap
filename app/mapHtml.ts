import { MAP_ATTRIBUTION, MAP_TILE_URL } from './config';
import { colors } from './theme';
import { LEAFLET_CSS, LEAFLET_JS } from './vendor/leaflet';

// The map page is built once. React Native talks to it with injectJavaScript
// (setMarkers, recenter) and it answers with postMessage (bounds, select).
// Leaflet is bundled with the app (spec 0008); only the tiles come from the network.
export function buildMapHtml() {
  return `<!DOCTYPE html>
<html>
<head>
  <meta name="viewport" content="width=device-width, initial-scale=1.0, maximum-scale=1.0, user-scalable=no" />
  <style>${LEAFLET_CSS}</style>
  <style>html, body, #map { height: 100%; margin: 0; padding: 0; }</style>
</head>
<body>
  <div id="map"></div>
  <script>${LEAFLET_JS}</script>
  <script>
    var map = L.map('map', { worldCopyJump: true }).setView([20, 0], 2);
    L.tileLayer(${JSON.stringify(MAP_TILE_URL)}, {
      attribution: ${JSON.stringify(MAP_ATTRIBUTION)},
      maxZoom: 19
    }).addTo(map);
    var layer = L.layerGroup().addTo(map);

    function send(message) {
      window.ReactNativeWebView.postMessage(JSON.stringify(message));
    }
    function sendBounds() {
      var b = map.getBounds();
      send({ type: 'bounds', bounds: {
        minLat: b.getSouth(), minLng: b.getWest(), maxLat: b.getNorth(), maxLng: b.getEast()
      } });
    }
    window.setMarkers = function (pets) {
      layer.clearLayers();
      pets.forEach(function (p) {
        L.circleMarker([p.lat, p.lng], {
          radius: 10, color: '#fff', weight: 2, fillColor: ${JSON.stringify(colors.primary)}, fillOpacity: 1
        }).on('click', function () { send({ type: 'select', id: p.id }); }).addTo(layer);
      });
    };
    window.recenter = function (lat, lng, zoom) {
      map.setView([lat, lng], zoom);
    };
    map.on('moveend', sendBounds);
    sendBounds();
  </script>
</body>
</html>`;
}
