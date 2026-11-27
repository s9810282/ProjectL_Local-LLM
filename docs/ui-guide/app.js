(() => {
  'use strict';
  const data = window.UI_GUIDE;
  const $ = id => document.getElementById(id);
  const esc = text => String(text ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
  const itemMap = new Map(data.items.map(item => [item.id, item]));
  const categoryMap = new Map(data.categories.map(category => [category.id, category]));
  const fileName = item => item.file.split('/').pop();
  let category = 'all';
  let currentItem = null;
  let toastTimer;

  function notify(message) {
    const openDialogs = document.querySelectorAll('dialog[open]');
    const host = openDialogs.length ? openDialogs[openDialogs.length - 1] : document.body;
    host.appendChild($('toast'));
    $('toast').textContent = message;
    $('toast').classList.add('show');
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => $('toast').classList.remove('show'), 2600);
  }

  async function copy(text, button) {
    let success = false;
    if (navigator.clipboard && window.isSecureContext) {
      try { await navigator.clipboard.writeText(text); success = true; } catch (_) { /* 파일 모드에서는 아래 방식으로 복사합니다. */ }
    }
    if (!success) {
      const input = document.createElement('textarea');
      input.value = text;
      input.setAttribute('aria-label', '복사할 경로');
      input.style.cssText = 'position:fixed;left:0;top:0;width:1px;height:1px;opacity:0';
      const parent = document.querySelector('dialog[open]') || document.body;
      parent.appendChild(input);
      input.focus(); input.select();
      try { success = document.execCommand('copy'); } catch (_) { success = false; }
      input.remove();
      button?.focus();
    }
    if (success) { notify('클립보드에 복사했습니다.'); return; }
    const parent = button?.parentElement || $('detailBody');
    let fallback = parent.querySelector('.manual-copy');
    if (!fallback) { fallback = document.createElement('textarea'); fallback.className = 'manual-copy'; fallback.readOnly = true; fallback.setAttribute('aria-label', '직접 복사할 내용'); parent.appendChild(fallback); }
    fallback.value = text; fallback.focus(); fallback.select();
    notify('선택된 내용을 Ctrl+C로 복사해주세요.');
  }

  function renderCategories() {
    $('categories').innerHTML = data.categories.map(c => {
      const total = data.items.filter(item => c.id === 'all' || item.category === c.id).length;
      return `<button class="nav-item ${category === c.id ? 'active' : ''}" data-category="${c.id}" aria-current="${category === c.id ? 'page' : 'false'}"><span class="nav-symbol" aria-hidden="true">${c.symbol}</span><span>${c.name}</span><span class="nav-count">${total}</span></button>`;
    }).join('');
  }

  function badges(item) {
    return `<span class="badge ${item.type === 'scene' ? 'scene' : ''}">${item.type === 'scene' ? '씬에서 수정' : '프리팹'}</span><span class="badge ${item.shared ? 'shared' : 'solo'}">${item.shared ? '공용 원본' : '화면 전용'}</span>`;
  }

  function diagram(item) {
    return `<div class="media-diagram" aria-label="${esc(item.title)} 구성 안내"><span class="diagram-icon" aria-hidden="true">${categoryMap.get(item.category).symbol}</span><span>${item.type === 'scene' ? 'SCENE HIERARCHY' : 'PREFAB STRUCTURE'} · 구성 안내</span></div>`;
  }

  function render() {
    const terms = $('search').value.normalize('NFKC').toLocaleLowerCase('ko').trim().split(/\s+/).filter(Boolean);
    const type = $('typeFilter').value;
    const items = data.items.filter(item => {
      const text = [item.title, item.description, item.file, item.node, item.tags, ...item.scope].join(' ').normalize('NFKC').toLocaleLowerCase('ko');
      return (category === 'all' || item.category === category) && (type === 'all' || item.type === type) && terms.every(term => text.includes(term));
    });
    $('listTitle').textContent = category === 'all' ? '전체 UI' : categoryMap.get(category).name;
    $('count').textContent = `${items.length}개 항목`;
    $('empty').hidden = items.length > 0;
    $('grid').innerHTML = items.map(item => `<article class="ui-card"><button class="card-open" data-item="${item.id}" aria-label="${esc(item.title)} 원본과 수정 위치 보기"><div class="card-media">${item.image ? `<img src="assets/${item.image}" alt="${esc(item.title)} 참고 화면" loading="lazy"><span class="image-label">실제 화면 · 참고 캡처</span>` : diagram(item)}</div><div class="card-content"><div class="badges">${badges(item)}</div><h3>${esc(item.title)}</h3><p class="card-description">${esc(item.description)}</p><p class="card-file" title="${esc(item.file)}">${esc(fileName(item))}</p></div></button><div class="card-bottom"><span>${categoryMap.get(item.category).name}</span><button class="copy-small" data-copy-item="${item.id}" aria-label="${esc(item.title)} 원본 경로 복사">경로 복사</button></div></article>`).join('');
    renderCategories();
  }

  function showItem(id, changeHash = true) {
    const item = itemMap.get(id);
    if (!item) return;
    currentItem = item;
    $('detailBody').innerHTML = `<header class="detail-top"><div class="badges">${badges(item)}</div><h2 id="detailTitle">${esc(item.title)}</h2><p>${esc(item.description)}</p><button class="dialog-close" data-close="detail" aria-label="상세 정보 닫기">×</button></header><div class="detail-layout"><div>${item.image ? `<button class="detail-image-button" data-zoom="${item.image}" aria-label="${esc(item.title)} 화면 크게 보기"><img src="assets/${item.image}" alt="${esc(item.title)} 참고 화면"></button><p class="image-caption">${esc(item.caption)}<br>이미지를 누르면 크게 볼 수 있습니다.</p>` : `<div class="card-media">${diagram(item)}</div><p class="image-caption">등록된 화면 캡처가 없는 항목입니다. 아래 원본 경로와 구성 위치를 확인하세요.</p>`}<section class="detail-section"><h3>함께 바뀌는 곳</h3><div class="scope-list">${item.scope.map(s => `<span>${esc(s)}</span>`).join('')}</div></section>${item.note ? `<section class="detail-section"><p class="detail-note">${esc(item.note)}</p></section>` : ''}${item.related?.length ? `<section class="detail-section"><h3>연결된 UI</h3><div class="related">${item.related.map(id => `<button class="related-button" data-item="${id}">${esc(itemMap.get(id).title)}</button>`).join('')}</div></section>` : ''}</div><div><section class="detail-section"><h3>${item.type === 'scene' ? '열어야 할 씬' : '열어야 할 원본 프리팹'}</h3><div class="path-box"><code>${esc(item.file)}</code><div class="copy-actions"><button data-copy="path">경로 복사</button><button data-copy="filename">파일명 복사</button></div></div></section><section class="detail-section"><h3>내부에서 수정할 위치</h3><pre class="tree">${esc(item.node)}</pre><div class="copy-actions"><button data-copy="node">오브젝트 위치 복사</button></div></section><section class="detail-section"><h3>어디를 수정하나요?</h3><ul>${item.steps.map(step => `<li>${esc(step)}</li>`).join('')}</ul></section><button class="item-link" data-copy="link">이 항목의 링크 복사</button></div></div>`;
    if (!$('detail').open) $('detail').showModal();
    $('detail').scrollTop = 0;
    if (changeHash) history.replaceState(null, '', `#ui=${encodeURIComponent(id)}`);
  }

  function readHash() {
    const params = new URLSearchParams(location.hash.slice(1));
    const id = params.get('ui');
    if (id && itemMap.has(id)) showItem(id, false);
  }

  document.addEventListener('click', event => {
    const button = event.target.closest('button');
    if (!button) return;
    if (button.dataset.category) { category = button.dataset.category; render(); }
    if (button.dataset.query) { category = 'all'; $('typeFilter').value = 'all'; $('search').value = button.dataset.query; render(); }
    if (button.dataset.item) showItem(button.dataset.item);
    if (button.dataset.copyItem) copy(itemMap.get(button.dataset.copyItem).file, button);
    if (button.dataset.close) $(button.dataset.close).close();
    if (button.dataset.copy && currentItem) {
      const values = {path: currentItem.file, filename: fileName(currentItem), node: currentItem.node, link: location.href};
      copy(values[button.dataset.copy], button);
    }
    if (button.dataset.zoom) {
      $('largeImage').src = `assets/${button.dataset.zoom}`;
      $('largeImage').alt = `${currentItem.title} 실제 참고 캡처`;
      $('largeCaption').textContent = currentItem.caption || currentItem.title;
      $('imageDialog').showModal();
    }
  });
  $('detail').addEventListener('close', () => {
    document.body.appendChild($('toast'));
    currentItem = null;
    history.replaceState(null, '', location.pathname + location.search);
  });
  for (const id of ['detail','help','imageDialog']) {
    $(id).addEventListener('click', event => {
      if (event.target !== $(id)) return;
      const rect = $(id).getBoundingClientRect();
      if (event.clientX < rect.left || event.clientX > rect.right || event.clientY < rect.top || event.clientY > rect.bottom) $(id).close();
    });
  }
  $('imageDialog').querySelector('.image-close').addEventListener('click', () => $('imageDialog').close());
  $('search').addEventListener('input', render);
  $('typeFilter').addEventListener('change', render);
  $('helpButton').addEventListener('click', () => $('help').showModal());
  $('viewHelp').addEventListener('click', () => $('help').showModal());
  $('reset').addEventListener('click', () => { category = 'all'; $('search').value = ''; $('typeFilter').value = 'all'; render(); });
  document.addEventListener('keydown', event => {
    if (event.key === '/' && !event.ctrlKey && !event.metaKey && !event.altKey && !/INPUT|TEXTAREA|SELECT/.test(event.target.tagName) && !document.querySelector('dialog[open]')) { event.preventDefault(); $('search').focus(); }
  });
  window.addEventListener('hashchange', readHash);
  render(); readHash();
})();
