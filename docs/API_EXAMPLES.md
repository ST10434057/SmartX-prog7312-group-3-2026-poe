# API Examples

Assume the API is running at `http://localhost:5088`.

## Health

```http
GET /api/health
```

## Register sensor

```http
POST /api/sensors
Content-Type: application/json

{
  "uniqueIdentifier": "AA:BB:CC:DD:EE:01",
  "displayName": "Hydroponics Node A",
  "location": "Facility A / Zone 1 / Sub-Zone B",
  "category": 1
}
```

## Float telemetry

```http
POST /api/telemetry/float
Content-Type: application/json

{
  "deviceId": "<sensor-guid>",
  "metric": "soil_moisture",
  "value": 55.4,
  "unit": "%",
  "timestamp": "2026-09-13T08:00:00Z",
  "correlationId": "demo-001"
}
```

For a critical moisture anomaly, send a value below 20. For a temperature spike use `temperature` above 45°C. For a critical power spike use `/api/telemetry/int`, metric `power_wattage`, and a value above 5000.

## Heavy mock seed

```http
POST /api/seed?devices=40&readingsPerDevice=25
```

This creates up to 1,000 strongly typed telemetry packets from jagged mock batches.
