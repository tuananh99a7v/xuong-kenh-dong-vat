// Kiểm tra API đang chạy. Cách dùng: node --test tests/api.test.mjs
// Mặc định gọi http://localhost:8080, đổi bằng biến BASE_URL. Test tự dọn dữ liệu nó tạo ra.
// Cần đã tạo chủ kênh từ trước (prompt 10); truyền LOGIN_USERNAME/LOGIN_PASSWORD, mặc định "chu-kenh".
import assert from 'node:assert/strict';
import { test } from 'node:test';

const base = (process.env.BASE_URL ?? 'http://localhost:8080') + '/api';
const loginUsername = process.env.LOGIN_USERNAME ?? 'chu-kenh';
const loginPassword = process.env.LOGIN_PASSWORD ?? '';

let sessionCookie = '';

async function call(method, path, body) {
  const response = await fetch(base + path, {
    method,
    headers: {
      ...(body === undefined ? {} : { 'Content-Type': 'application/json' }),
      ...(sessionCookie ? { Cookie: sessionCookie } : {}),
    },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  const text = await response.text();
  return { status: response.status, body: text ? JSON.parse(text) : null };
}

// Node fetch không tự giữ cookie qua các lần gọi như trình duyệt, phải tự chép lại.
const loginResponse = await fetch(base + '/auth/login', {
  method: 'POST',
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify({ username: loginUsername, password: loginPassword }),
});
if (!loginResponse.ok) {
  throw new Error(
    `Đăng nhập thất bại (${loginResponse.status}). Truyền LOGIN_USERNAME/LOGIN_PASSWORD đúng tài khoản đã tạo, ` +
      'hoặc tạo chủ kênh trước bằng màn /dang-nhap.',
  );
}
sessionCookie = (loginResponse.headers.get('set-cookie') ?? '').split(';')[0];

const get = async path => (await call('GET', path)).body;
const update = v => ({
  version: v.version, title: v.title, stage: v.stage, publishDate: v.publishDate, scenes: v.scenes, caption: v.caption, tags: v.tags,
  facts: v.facts, sources: v.sources, aiDraft: v.aiDraft, credits: v.credits, doneChecks: v.doneChecks, posts: v.posts,
  speciesId: v.speciesId, hookType: v.hookType,
});
const noId = s => { const { id, ...rest } = s; return rest; };

const channelId = (await get('/channels'))[0].id;

test('máy chủ và database sẵn sàng', async () => {
  const health = await get('/health');
  assert.equal(health.status, 'ok');
  assert.equal(health.role, 'api');
});

test('việc nền: danh sách đọc được, việc không có trả 404', async () => {
  assert.ok(Array.isArray(await get('/jobs')));
  const missing = '00000000-0000-0000-0000-000000000000';
  assert.equal((await call('GET', `/jobs/${missing}`)).status, 404);
  assert.equal((await call('POST', `/jobs/${missing}/cancel`)).status, 404);
  assert.equal((await call('POST', `/jobs/${missing}/retry`)).status, 404);
});

test('dữ liệu mẫu đủ 62 ý tưởng, ý nào cũng có nguồn', async () => {
  const seed = (await get('/ideas')).filter(x => x.origin === 'seed');
  assert.equal(seed.length, 62);
  assert.ok(seed.every(x => x.sources.length > 0 && x.sources.every(s => s.url.startsWith('http'))));
  assert.equal((await get('/scripts/ids')).length, 10);
});

test('ý có kịch bản sẵn thì dùng kịch bản đó, ý chưa có thì chia dữ kiện thành cảnh', async () => {
  const script = await call('POST', '/videos', { channelId, ideaId: 'bach-tuoc-ba-tim' });
  const again = await call('POST', '/videos', { channelId, ideaId: 'bach-tuoc-ba-tim' });
  const outline = await call('POST', '/videos', { channelId, ideaId: 'bar-tailed-godwit-record' });
  try {
    assert.equal(script.status, 201);
    assert.equal(script.body.channelId, channelId);
    assert.equal(script.body.title, 'Bạch tuộc có ba trái tim');
    assert.equal(script.body.scenes.length, 7);
    assert.equal(script.body.stage, 'writing');
    assert.ok(script.body.scenes.every(s => s.id), 'mọi cảnh phải có mã');
    assert.equal(new Set(script.body.scenes.map(s => s.id)).size, script.body.scenes.length, 'mã cảnh không trùng trong một video');
    assert.ok(!(await get('/scripts')).some(x => x.ideaId === 'bach-tuoc-ba-tim'), 'kịch bản đã dùng phải ra khỏi danh sách');

    // Cùng một kịch bản nhưng tạo hai lần thì mã cảnh khác nhau.
    assert.equal(again.body.scenes.map(x => x.narration).join('|'), script.body.scenes.map(x => x.narration).join('|'));
    const sharedIds = script.body.scenes.map(x => x.id).filter(id => again.body.scenes.some(x => x.id === id));
    assert.equal(sharedIds.length, 0);

    assert.ok(outline.body.scenes.some(x => x.narration === 'Quãng đường khoảng 13.560 km, hết 11 ngày và một giờ.'), 'không được cắt giữa số');
    assert.equal(outline.body.scenes.map(x => x.narration).slice(1, -1).join(' '), outline.body.facts);
    assert.equal((await call('POST', '/videos', { channelId, ideaId: 'khong-co' })).status, 404);
  } finally {
    await call('DELETE', `/videos/${script.body.id}`);
    await call('DELETE', `/videos/${again.body.id}`);
    await call('DELETE', `/videos/${outline.body.id}`);
  }
});

test('sửa video, chặn ghi đè khi bản đã cũ, xóa rồi lấy lại', async () => {
  const { body: video } = await call('POST', '/videos', { channelId });
  const path = `/videos/${video.id}`;
  try {
    const change = {
      ...update(video), title: '  Thử <b>nghiệm</b> 🐙 ', stage: 'posted', publishDate: '2027-01-05',
      scenes: [{ narration: 'Một', onScreenText: '1', footage: 'a', keyword: 'cat' }, { narration: 'Hai', onScreenText: '', footage: '', keyword: '' }],
      sources: [{ name: 'Tốt', url: 'https://example.org/a' }, { name: 'Xấu', url: 'javascript:alert(1)' }],
      credits: [{ link: 'https://example.org/v', author: 'An', license: 'CC BY' }], doneChecks: ['loai', 'loai', 'ai'],
      // Từ prompt 19, views/retention/likes/newFollowers gửi lên bị PUT bỏ qua (chỉ MetricsWriter mới ghi được).
      posts: [{ platform: 'youTube', url: 'https://youtu.be/x', views: 1000, retention: 71.5, likes: 5, newFollowers: 2 }, { platform: 'tikTok', url: '', views: 300 }],
      hookType: 'con-so',
    };
    const saved = await call('PUT', path, change);
    assert.equal(saved.status, 200);
    assert.notEqual(saved.body.version, video.version);

    const again = await get(path);
    assert.equal(again.title, 'Thử <b>nghiệm</b> 🐙');
    assert.equal(again.publishDate, '2027-01-05');
    assert.deepEqual(again.scenes.map(noId), change.scenes);
    assert.ok(again.scenes.every(s => s.id), 'máy chủ phải sinh mã cho cảnh chưa có mã');
    assert.equal(new Set(again.scenes.map(s => s.id)).size, again.scenes.length);
    assert.deepEqual(again.sources, [{ name: 'Tốt', url: 'https://example.org/a' }]);
    assert.deepEqual(again.doneChecks, ['loai', 'ai']);
    assert.equal(again.hookType, 'con-so');
    // tikTok rỗng (không url, không publishedAt, không số liệu) nên bị bỏ; youTube còn link nên giữ lại.
    assert.equal(again.posts.length, 1);
    assert.equal(again.posts[0].platform, 'youTube');
    assert.equal(again.posts[0].views, null, 'PUT không còn ghi số liệu, phải bỏ qua views gửi lên');
    assert.ok(again.posts[0].publishedAt, 'lần đầu có link phải tự gán publishedAt bằng lúc lưu');

    // Số liệu chỉ ghi qua POST .../metrics (MetricsWriter).
    const metric = await call('POST', `${path}/metrics`, { platform: 'youTube', views: 1234, retention: 71.5, likes: 5, newFollowers: 2 });
    assert.equal(metric.status, 204);
    const withMetric = await get(path);
    assert.equal(withMetric.posts[0].views, 1234);
    assert.equal(withMetric.posts[0].retention, 71.5);

    const stats = await get('/stats');
    assert.ok(stats.videosWithViews >= 1);
    assert.ok(stats.byPlatform.some(x => x.key === 'youTube'));

    const stale = await call('PUT', path, change);
    assert.equal(stale.status, 409);
    assert.equal(stale.body.version, withMetric.version);

    // Sửa tiêu đề (không đụng posts) không được làm mất số liệu đã lấy qua MetricsWriter.
    const renameOnly = await call('PUT', path, { ...update(withMetric), title: 'Tên khác' });
    assert.equal(renameOnly.status, 200);
    assert.equal(renameOnly.body.posts[0].views, 1234, 'sửa tiêu đề không được xóa trắng số liệu mới nhất');
    assert.deepEqual(renameOnly.body.scenes.map(s => s.id), again.scenes.map(s => s.id));

    assert.equal((await call('DELETE', path)).status, 204);
    assert.equal((await call('GET', path)).status, 404);
    const restored = await call('POST', `${path}/restore`);
    assert.equal(restored.status, 200);
    assert.equal(restored.body.scenes.length, 2);
  } finally {
    await call('DELETE', path);
  }
});

test('dữ liệu sai bị từ chối', async () => {
  const { body: video } = await call('POST', '/videos', { channelId });
  try {
    const path = `/videos/${video.id}`;
    assert.equal((await call('PUT', path, { ...update(video), stage: 'bay' })).status, 400);
    assert.equal((await call('PUT', path, { ...update(video), scenes: null })).status, 400);
    assert.equal((await call('PUT', path, { ...update(video), posts: [{ platform: 'tikTok', views: -1 }] })).status, 400);
    const dupId = video.scenes[0].id;
    assert.equal((await call('PUT', path, {
      ...update(video), scenes: [{ ...video.scenes[0] }, { ...video.scenes[0], id: dupId, narration: 'Khác' }],
    })).status, 400, 'hai cảnh trùng mã phải bị từ chối');
    assert.equal((await call('POST', '/ideas', { hook: '', animal: 'Mèo', group: 'thu' })).status, 400);
    assert.equal((await call('POST', '/ideas', { hook: 'a', animal: 'Mèo', group: 'khac' })).status, 400);
  } finally {
    await call('DELETE', `/videos/${video.id}`);
  }
});

test('thêm ý tưởng của mình, xóa rồi lấy lại; kho có sẵn không xóa được', async () => {
  const added = await call('POST', '/ideas', { hook: 'Ý thử', animal: 'Mèo', fact: 'Mèo ngủ nhiều.', group: 'thu', sourceUrls: ['https://example.org/meo', 'javascript:1'] });
  assert.equal(added.status, 201);
  assert.deepEqual(added.body.sources, [{ name: 'example.org', url: 'https://example.org/meo' }]);
  assert.equal((await get('/ideas'))[0].id, added.body.id);
  assert.equal((await call('DELETE', `/ideas/${added.body.id}`)).status, 204);
  assert.equal((await call('POST', `/ideas/${added.body.id}/restore`)).status, 200);
  assert.equal((await call('DELETE', `/ideas/${added.body.id}`)).status, 204);
  assert.equal((await call('DELETE', '/ideas/bach-tuoc-ba-tim')).status, 404);
});

test('xếp lịch theo thứ đã chọn, tránh ngày đã có video, hoàn tác được', async () => {
  const channel = (await get('/channels')).find(c => c.id === channelId);
  const before = (await get('/videos')).filter(x => x.publishDate).length;
  const { body: busy } = await call('POST', '/videos', { channelId });
  const { body: waiting } = await call('POST', '/videos', { channelId });
  try {
    // 2099-01-05 là thứ Hai
    await call('PUT', `/videos/${busy.id}`, { ...update(busy), publishDate: '2099-01-05' });
    assert.equal((await call('PUT', `/channels/${channelId}`, { ...channel, postDays: [1, 3, 9] })).status, 200);
    assert.deepEqual((await get('/channels')).find(c => c.id === channelId).postDays, [1, 3]);

    const unused = (await get('/scripts')).length;
    const { body: result } = await call('POST', '/schedule', { channelId, from: '2099-01-05', includeScripts: true });
    assert.equal(result.created.length, unused);
    assert.ok(result.scheduled.includes(waiting.id));
    const mine = (await get('/videos')).filter(x => [...result.created, ...result.scheduled].includes(x.id));
    const dates = mine.map(x => x.publishDate);
    assert.ok(!dates.includes('2099-01-05'));
    assert.ok(dates.includes('2099-01-07'));
    assert.equal(new Set(dates).size, dates.length);
    assert.ok(dates.every(d => [1, 3].includes(new Date(d + 'T00:00:00Z').getUTCDay())));

    assert.equal((await call('POST', '/schedule/undo', result)).status, 204);
    assert.equal((await get('/videos')).filter(x => x.publishDate).length, before + 1);
    assert.equal((await get('/scripts')).length, unused);
  } finally {
    await call('PUT', `/channels/${channelId}`, channel);
    await call('DELETE', `/videos/${busy.id}`);
    await call('DELETE', `/videos/${waiting.id}`);
  }
});

test('Claude: lấy câu lệnh rồi dán câu trả lời vào, không cần khóa API', async () => {
  const { body: video } = await call('POST', '/videos', { channelId, ideaId: 'chan-tac-ke' });
  const ids = [];
  try {
    const { body: prompt } = await call('POST', '/ai/prompt', { task: 'script', channelId, videoId: video.id });
    assert.equal(prompt.needsWeb, false);
    assert.ok(prompt.prompt.includes(video.facts));

    const answer = 'Đây nhé [1]:\n```json\n' + JSON.stringify({
      scenes: ['Một', 'Hai', 'Ba'].map(x => ({ narration: x, onScreenText: x, footage: 'cảnh', keyword: 'gecko' })), caption: 'Mô tả', tags: '#dongvat', facts: 'không được dùng',
    }) + '\n```\nChúc bạn quay vui!';
    const { body: script } = await call('POST', '/ai/run', { task: 'script', channelId, videoId: video.id, answer });
    assert.equal(script.video.scenes.length, 3);
    assert.equal(script.video.aiDraft, true);
    assert.equal(script.video.facts, video.facts, 'đã có dữ kiện thì giữ nguyên');
    assert.ok(script.video.scenes.every(s => s.id), 'cảnh Claude viết cũng phải có mã');
    assert.equal(new Set(script.video.scenes.map(s => s.id)).size, script.video.scenes.length);
    assert.deepEqual((await get(`/videos/${video.id}`)).sources, video.sources, 'nguồn không được mất');

    const bad = await call('POST', '/ai/run', { task: 'script', channelId, videoId: video.id, answer: 'xin lỗi, {hỏng' });
    assert.equal(bad.status, 422);
    assert.ok(bad.body.title.length > 0);

    const { body: hooks } = await call('POST', '/ai/run', { task: 'hooks', channelId, videoId: video.id, answer: '["a","b","c","d","e","f"]' });
    assert.equal(hooks.hooks.length, 5);

    const { body: names } = await call('POST', '/ai/run', { task: 'names', channelId, answer: '[{"name":"Thú Lạ","intro":"Chuyện lạ mỗi ngày"}]' });
    assert.equal(names.names[0].name, 'Thú Lạ');

    const { body: found } = await call('POST', '/ai/run', {
      task: 'ideas', channelId, topic: 'đêm',
      answer: JSON.stringify([
        { hook: 'Có nguồn', animal: 'Cú', group: 'chim', format: 'la', fact: 'Bay êm.', sources: [{ name: 'Bảo tàng', url: 'https://example.org/cu' }] },
        { hook: 'Không nguồn', animal: 'Dơi', group: 'thu', fact: 'Treo ngược.', sources: [{ name: 'x', url: 'javascript:1' }] },
      ]),
    });
    ids.push(...found.ideas.map(x => x.id));
    assert.deepEqual(found.ideas.map(x => [x.hook, x.isChecked, x.format]), [['Có nguồn', false, 'su-that']]);

    const { body: unchecked } = await call('POST', '/videos', { channelId, ideaId: ids[0] });
    assert.equal(unchecked.sourcesUnchecked, true);
    await call('POST', `/ideas/${ids[0]}/check`);
    assert.equal((await get(`/videos/${unchecked.id}`)).sourcesUnchecked, false);
    await call('DELETE', `/videos/${unchecked.id}`);

    if (!(await get('/ai/status')).enabled) assert.equal((await call('POST', '/ai/run', { task: 'names', channelId })).status, 503);
  } finally {
    for (const id of ids) await call('DELETE', `/ideas/${id}`);
    await call('DELETE', `/videos/${video.id}`);
  }
});
