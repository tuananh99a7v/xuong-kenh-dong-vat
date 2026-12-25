#!/usr/bin/env node
// Prompt 15 bước 1: thử tay giao thức TikTok Content Posting API (hộp thư/Sandbox) TRƯỚC khi viết mã
// thật trong XuongKenh.Api. Không phải một phần của app, không chạy tự động, không được gọi từ test.
//
// Dùng:
//   TIKTOK_CLIENT_KEY=... TIKTOK_CLIENT_SECRET=... node cong-cu/thu-tiktok.mjs <đường-dẫn-mp4-nhỏ>
//
// Cần trước: app TikTok for Developers có Sandbox, tài khoản của bạn đã thêm vào Sandbox, Login Kit
// kiểu Desktop + Content Posting API, địa chỉ gọi về http://localhost:8787/callback (sửa nếu khác).
//
// Việc này không tự làm thay được (docs/07 mục 7): tạo app + Sandbox TikTok là việc của người dùng.

import { createServer } from 'node:http';
import { createHash, randomBytes } from 'node:crypto';
import { readFileSync, statSync } from 'node:fs';
import { setTimeout as sleep } from 'node:timers/promises';

const CLIENT_KEY = process.env.TIKTOK_CLIENT_KEY;
const CLIENT_SECRET = process.env.TIKTOK_CLIENT_SECRET;
const REDIRECT_URI = process.env.TIKTOK_REDIRECT_URI ?? 'http://localhost:8787/callback';
const FILE_PATH = process.argv[2];

if (!CLIENT_KEY || !CLIENT_SECRET) {
  console.error('Thiếu TIKTOK_CLIENT_KEY hoặc TIKTOK_CLIENT_SECRET trong biến môi trường.');
  process.exit(1);
}
if (!FILE_PATH) {
  console.error('Dùng: node cong-cu/thu-tiktok.mjs <đường-dẫn-mp4-nhỏ>');
  process.exit(1);
}

// PKCE của TikTok ở dạng HEX (không phải base64url như chuẩn RFC 7636 chung).
const verifier = randomBytes(32).toString('hex'); // 64 ký tự hex, trong khoảng 43-128 TikTok yêu cầu
const challenge = createHash('sha256').update(verifier).digest('hex');

const SCOPES = ['user.info.basic', 'video.upload', 'video.list'].join(',');

async function waitForCode() {
  const state = randomBytes(8).toString('hex');
  const url = new URL('https://www.tiktok.com/v2/auth/authorize/');
  url.searchParams.set('client_key', CLIENT_KEY);
  url.searchParams.set('scope', SCOPES);
  url.searchParams.set('response_type', 'code');
  url.searchParams.set('redirect_uri', REDIRECT_URI);
  url.searchParams.set('state', state);
  url.searchParams.set('code_challenge', challenge);
  url.searchParams.set('code_challenge_method', 'S256');

  console.log('\nMở địa chỉ này, đăng nhập bằng tài khoản đã thêm vào Sandbox:\n');
  console.log(url.toString());
  console.log(`\nĐang chờ TikTok gọi lại ${REDIRECT_URI} ...`);

  const { port } = new URL(REDIRECT_URI);
  return new Promise((resolve, reject) => {
    const server = createServer((req, res) => {
      const got = new URL(req.url, REDIRECT_URI);
      res.end('Đã nhận, quay lại cửa sổ dòng lệnh.');
      server.close();
      if (got.searchParams.get('state') !== state) return reject(new Error('state không khớp'));
      const code = got.searchParams.get('code');
      if (!code) return reject(new Error(`TikTok từ chối: ${got.searchParams.get('error')} — ${got.searchParams.get('error_description')}`));
      resolve(code);
    });
    server.listen(Number(port) || 8787);
  });
}

async function exchangeCode(code) {
  const res = await fetch('https://open.tiktokapis.com/v2/oauth/token/', {
    method: 'POST',
    headers: { 'Content-Type': 'application/x-www-form-urlencoded', 'Cache-Control': 'no-cache' },
    body: new URLSearchParams({
      client_key: CLIENT_KEY, client_secret: CLIENT_SECRET, code, grant_type: 'authorization_code',
      redirect_uri: REDIRECT_URI, code_verifier: verifier,
    }),
  });
  const body = await res.json();
  console.log('\noauth/token/ trả về:', JSON.stringify(body, null, 2));
  if (!res.ok || body.error) throw new Error(`Đổi code lỗi: ${body.error ?? res.status} — ${body.error_description ?? ''}`);
  return body.access_token;
}

// Quy tắc chia mảnh của Media Transfer Guide: mỗi mảnh 5-64 MB, trừ mảnh cuối được nhỏ hơn 5 MB
// (phần dư); tệp nhỏ hơn 64 MB thì một mảnh duy nhất bằng đúng kích thước tệp.
function planChunks(size) {
  const MIN = 5 * 1024 * 1024, MAX = 64 * 1024 * 1024;
  if (size <= MAX) return { chunkSize: size, totalChunks: 1 };
  const chunkSize = MAX;
  const totalChunks = Math.ceil(size / chunkSize);
  if (size - (totalChunks - 1) * chunkSize < MIN && totalChunks > 1) {
    console.warn('Cảnh báo: mảnh cuối nhỏ hơn 5 MB, theo tài liệu vẫn được chấp nhận vì là phần dư.');
  }
  return { chunkSize, totalChunks };
}

async function initInboxUpload(accessToken, size) {
  const { chunkSize, totalChunks } = planChunks(size);
  const res = await fetch('https://open.tiktokapis.com/v2/post/publish/inbox/video/init/', {
    method: 'POST',
    headers: { Authorization: `Bearer ${accessToken}`, 'Content-Type': 'application/json' },
    body: JSON.stringify({
      source_info: { source: 'FILE_UPLOAD', video_size: size, chunk_size: chunkSize, total_chunk_count: totalChunks },
    }),
  });
  const body = await res.json();
  console.log('\ninbox/video/init/ trả về:', JSON.stringify(body, null, 2));
  if (!res.ok || body.error?.code !== 'ok') throw new Error(`init lỗi: ${body.error?.code} — ${body.error?.message}`);
  return { publishId: body.data.publish_id, uploadUrl: body.data.upload_url, chunkSize, totalChunks };
}

async function uploadChunks(uploadUrl, buffer, chunkSize, totalChunks) {
  for (let i = 0; i < totalChunks; i++) {
    const start = i * chunkSize;
    const end = Math.min(start + chunkSize, buffer.length) - 1;
    const chunk = buffer.subarray(start, end + 1);
    console.log(`Gửi mảnh ${i + 1}/${totalChunks}: bytes ${start}-${end}/${buffer.length}`);
    const res = await fetch(uploadUrl, {
      method: 'PUT',
      headers: { 'Content-Type': 'video/mp4', 'Content-Range': `bytes ${start}-${end}/${buffer.length}`, 'Content-Length': String(chunk.length) },
      body: chunk,
    });
    if (!res.ok) throw new Error(`Tải mảnh ${i + 1} lỗi: ${res.status} — ${await res.text()}`);
  }
}

async function pollStatus(accessToken, publishId) {
  for (let i = 0; i < 20; i++) {
    const res = await fetch('https://open.tiktokapis.com/v2/post/publish/status/fetch/', {
      method: 'POST',
      headers: { Authorization: `Bearer ${accessToken}`, 'Content-Type': 'application/json' },
      body: JSON.stringify({ publish_id: publishId }),
    });
    const body = await res.json();
    console.log(`\nLần hỏi ${i + 1}:`, JSON.stringify(body, null, 2));
    const status = body.data?.status;
    if (status && status !== 'PROCESSING_UPLOAD' && status !== 'PROCESSING_DOWNLOAD') return status;
    await sleep(3000);
  }
  return 'TIMEOUT';
}

const buffer = readFileSync(FILE_PATH);
const size = statSync(FILE_PATH).size;
console.log(`Tệp ${FILE_PATH}: ${size} byte.`);

const code = await waitForCode();
const accessToken = await exchangeCode(code);
const { publishId, uploadUrl, chunkSize, totalChunks } = await initInboxUpload(accessToken, size);
await uploadChunks(uploadUrl, buffer, chunkSize, totalChunks);
const finalStatus = await pollStatus(accessToken, publishId);
console.log(`\nKết quả cuối: ${finalStatus}`);
