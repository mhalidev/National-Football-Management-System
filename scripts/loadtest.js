import http from 'k6/http';
import { check, sleep } from 'k6';

export const options = {
  vus: 30,
  duration: '30s',
  thresholds: { http_req_duration: ['p(95)<800'], checks: ['rate>0.99'] },
};
const BASE = __ENV.BASE || 'http://host.docker.internal:8080';

export default function () {
  for (const p of ['/', '/fixtures', '/results', '/health']) {
    const r = http.get(BASE + p);
    check(r, { [p + ' is 200']: (x) => x.status === 200 });
  }
  sleep(0.5);
}
