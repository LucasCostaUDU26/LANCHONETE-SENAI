(() => {
  'use strict';

  const STORAGE_KEY = 'senai-lanchonete-demo-v1';
  const SETTINGS_VIEW = 'admin-loja';
  const readState = () => {
    try { return JSON.parse(localStorage.getItem(STORAGE_KEY) || '{}'); }
    catch { return {}; }
  };
  const writeState = state => localStorage.setItem(STORAGE_KEY, JSON.stringify(state));
  const escapeHtml = value => String(value ?? '').replace(/[&<>"']/g, char => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[char]);
  const adminUser = () => {
    try { return JSON.parse(sessionStorage.getItem('senai-user') || 'null')?.perfil === 'funcionario'; }
    catch { return false; }
  };
  let settingsOpen = false;
  const handledForms = new WeakSet();

  function updateStoreAppearance() {
    const settings = readState().storeSettings || {};
    const app = document.querySelector('#app');
    if (!app) return;
    app.style.backgroundColor = settings.backgroundColor || '';
    app.style.backgroundImage = settings.backgroundImage ? `linear-gradient(rgba(255,255,255,.82), rgba(255,255,255,.82)), url("${settings.backgroundImage}")` : '';
    app.style.backgroundSize = settings.backgroundImage ? 'cover' : '';
    app.style.backgroundPosition = settings.backgroundImage ? 'center' : '';
    app.style.backgroundAttachment = settings.backgroundImage ? 'fixed' : '';
  }

  function addAdminTab() {
    const nav = document.querySelector('#navigation');
    if (!nav || !adminUser() || nav.querySelector('[data-admin-store]')) return;
    const button = document.createElement('button');
    button.type = 'button';
    button.className = 'nav-link';
    button.dataset.adminStore = 'true';
    button.textContent = 'Loja e conteúdo';
    nav.append(button);
  }

  function ensureProductPhotoControls() {
    if (!adminUser()) return;
    const form = document.querySelector('#product-form');
    if (!form || form.querySelector('[data-product-photo]')) return;
    const field = document.createElement('label');
    field.dataset.productPhoto = 'true';
    field.innerHTML = 'Foto do produto <input type="file" accept="image/*" capture="environment" data-product-image-file><small>Escolha uma foto ou use a câmera do celular (máx. 2 MB).</small><img data-product-image-preview alt="Prévia da foto" hidden style="max-width:120px;border-radius:12px;margin-top:8px">';
    form.append(field);
    const imageInput = form.querySelector('[name="imagem"]');
    if (imageInput) imageInput.dataset.productImageValue = 'true';
    else {
      const hidden = document.createElement('input');
      hidden.type = 'hidden'; hidden.name = 'imagem'; hidden.dataset.productImageValue = 'true';
      form.append(hidden);
    }
  }

  function recipesMarkup(recipes) {
    return recipes.length ? `<div class="admin-feature-list">${recipes.map((recipe, index) => `<article class="admin-feature-card"><div><h3>${escapeHtml(recipe.nome)}</h3><p>${escapeHtml(recipe.descricao)}</p></div><button class="button button-light" type="button" data-delete-recipe="${index}" aria-label="Excluir receita">Excluir</button></article>`).join('')}</div>` : '<p class="empty-state">Nenhuma receita cadastrada ainda.</p>';
  }

  function renderStoreAdmin() {
    const state = readState();
    const settings = state.storeSettings || {};
    const recipes = state.recipes || [];
    const feedback = (state.tickets || []).slice().reverse();
    const app = document.querySelector('#app');
    app.innerHTML = `<section class="page-heading"><p class="eyebrow">PORTAL ADMINISTRATIVO</p><h1>Loja e conteúdo</h1><p>Personalize a vitrine, configure seus links e organize receitas e feedback.</p></section>
      <section class="admin-feature-grid">
        <article class="admin-feature-panel"><p class="eyebrow">APARÊNCIA</p><h2>Layout e plano de fundo</h2><form id="store-settings-form" class="admin-feature-form">
          <label>Cor de fundo <input name="backgroundColor" type="color" value="${escapeHtml(settings.backgroundColor || '#f4f6f9')}"></label>
          <label>Adicionar foto de fundo <input name="backgroundFile" type="file" accept="image/*" capture="environment"><small>Envie uma imagem de até 2 MB.</small></label>
          <label>Ou informe o endereço de uma imagem <input name="backgroundUrl" type="url" placeholder="https://…" value="${escapeHtml(settings.backgroundUrl || '')}"></label>
          <label>Buscar imagens na web <input name="imageSearch" type="search" placeholder="Ex.: lanchonete, hambúrguer"></label>
          <button class="button button-light" type="button" data-image-search>Buscar no Google Imagens</button>
          <button class="button button-primary" type="submit">Salvar aparência</button>
          ${settings.backgroundImage ? '<button class="button button-light" type="button" data-remove-background>Remover foto de fundo</button>' : ''}
        </form><p class="hint">Ao buscar imagens, confira a licença e os direitos de uso antes de adicioná-las à loja.</p></article>
        <article class="admin-feature-panel"><p class="eyebrow">CONTATO E PAGAMENTO</p><h2>Links da loja</h2><form id="store-links-form" class="admin-feature-form">
          <label>WhatsApp (número com DDI e DDD) <input name="whatsappNumber" inputmode="tel" placeholder="5511999999999" value="${escapeHtml(settings.whatsappNumber || '')}"></label>
          <label>Link de pagamento PIX <input name="pixUrl" type="url" placeholder="https://…" value="${escapeHtml(settings.pixUrl || '')}"></label>
          <button class="button button-primary" type="submit">Salvar links</button>
        </form><p class="hint">O link PIX é apenas um atalho fornecido pela loja; pagamentos de pedidos continuam pelo checkout configurado.</p>
          ${settings.whatsappNumber ? `<a class="button button-light" target="_blank" rel="noopener noreferrer" href="https://wa.me/${encodeURIComponent(settings.whatsappNumber.replace(/\D/g, ''))}">Abrir WhatsApp</a>` : ''}
          ${settings.pixUrl ? `<a class="button button-light" target="_blank" rel="noopener noreferrer" href="${escapeHtml(settings.pixUrl)}">Abrir link PIX</a>` : ''}</article>
        <article class="admin-feature-panel"><p class="eyebrow">CONTEÚDO</p><h2>Receitas</h2><form id="recipe-form" class="admin-feature-form"><label>Nome da receita <input name="nome" required maxlength="80"></label><label>Descrição / preparo <textarea name="descricao" required maxlength="500" rows="3"></textarea></label><button class="button button-primary" type="submit">Adicionar receita</button></form>${recipesMarkup(recipes)}</article>
        <article class="admin-feature-panel"><p class="eyebrow">CLIENTES</p><h2>Feedback e solicitações</h2>${feedback.length ? `<div class="admin-feature-list">${feedback.map(item => `<article class="admin-feature-card"><div><h3>${escapeHtml(item.assunto || 'Feedback')}</h3><p>${escapeHtml(item.mensagem || item.descricao || '')}</p><small>${escapeHtml(item.clienteEmail || 'Cliente')} · ${escapeHtml(item.status || 'Recebido')}</small></div></article>`).join('')}</div>` : '<p class="empty-state">Ainda não há feedback recebido.</p>'}</article>
      </section>`;
    updateStoreAppearance();
  }

  function showToast(message) {
    const region = document.querySelector('#toast-region');
    if (region) { const item = document.createElement('div'); item.className = 'toast'; item.textContent = message; region.append(item); setTimeout(() => item.remove(), 3500); }
  }

  document.addEventListener('click', event => {
    const tab = event.target.closest('[data-admin-store]');
    if (tab && adminUser()) { settingsOpen = true; renderStoreAdmin(); document.querySelectorAll('#navigation .nav-link').forEach(button => button.classList.toggle('active', button === tab)); return; }
    if (settingsOpen && event.target.closest('[data-view]')) settingsOpen = false;
    if (event.target.closest('[data-image-search]')) {
      const query = document.querySelector('[name="imageSearch"]')?.value.trim();
      if (!query) { showToast('Digite o que deseja buscar.'); return; }
      window.open(`https://www.google.com/search?tbm=isch&q=${encodeURIComponent(query)}`, '_blank', 'noopener,noreferrer');
    }
    if (event.target.closest('[data-remove-background]')) {
      const state = readState(); state.storeSettings = { ...(state.storeSettings || {}), backgroundImage: '', backgroundUrl: '' }; writeState(state); renderStoreAdmin(); showToast('Foto de fundo removida.');
    }
    const deleteRecipe = event.target.closest('[data-delete-recipe]');
    if (deleteRecipe && adminUser()) {
      const state = readState(); state.recipes = state.recipes || []; state.recipes.splice(Number(deleteRecipe.dataset.deleteRecipe), 1); writeState(state); renderStoreAdmin(); showToast('Receita removida.');
    }
  });

  document.addEventListener('change', event => {
    if (event.target.matches('[data-product-image-file]')) {
      const file = event.target.files?.[0];
      const preview = event.target.closest('form')?.querySelector('[data-product-image-preview]');
      if (!file) return;
      if (!file.type.startsWith('image/') || file.size > 2 * 1024 * 1024) { event.target.value = ''; showToast('Escolha uma imagem de até 2 MB.'); return; }
      const reader = new FileReader();
      reader.onload = () => { if (preview) { preview.src = reader.result; preview.hidden = false; } };
      reader.readAsDataURL(file);
    }
  });

  document.addEventListener('submit', event => {
    const form = event.target;
    if (!adminUser()) return;
    if (form.id === 'product-form') {
      const file = form.querySelector('[data-product-image-file]')?.files?.[0];
      if (!file || handledForms.has(form)) return;
      event.preventDefault(); event.stopImmediatePropagation();
      if (!file.type.startsWith('image/') || file.size > 2 * 1024 * 1024) { showToast('Escolha uma imagem de até 2 MB.'); return; }
      const reader = new FileReader();
      reader.onload = () => {
        const imageInput = form.querySelector('[name="imagem"]');
        if (imageInput) imageInput.value = reader.result;
        handledForms.add(form);
        form.requestSubmit();
        setTimeout(() => handledForms.delete(form), 0);
      };
      reader.readAsDataURL(file);
      return;
    }
    if (form.id === 'store-settings-form') {
      event.preventDefault();
      const data = new FormData(form); const state = readState();
      const settings = state.storeSettings || {};
      settings.backgroundColor = data.get('backgroundColor');
      const url = String(data.get('backgroundUrl') || '').trim();
      if (url && !/^https:\/\//i.test(url)) { showToast('Use um endereço de imagem HTTPS.'); return; }
      settings.backgroundUrl = url;
      const file = data.get('backgroundFile');
      const saveSettings = image => { if (image !== undefined) settings.backgroundImage = image; state.storeSettings = settings; writeState(state); updateStoreAppearance(); showToast('Aparência salva.'); renderStoreAdmin(); };
      if (file instanceof File && file.size) {
        if (!file.type.startsWith('image/') || file.size > 2 * 1024 * 1024) { showToast('Escolha uma imagem de até 2 MB.'); return; }
        const reader = new FileReader(); reader.onload = () => saveSettings(reader.result); reader.readAsDataURL(file);
      } else saveSettings(url || settings.backgroundImage || '');
      return;
    }
    if (form.id === 'store-links-form') {
      event.preventDefault(); const data = new FormData(form); const state = readState(); const settings = state.storeSettings || {};
      const phone = String(data.get('whatsappNumber') || '').replace(/\D/g, '');
      const pixUrl = String(data.get('pixUrl') || '').trim();
      if (phone && (phone.length < 10 || phone.length > 15)) { showToast('Informe um número de WhatsApp válido com DDI e DDD.'); return; }
      if (pixUrl && !/^https:\/\//i.test(pixUrl)) { showToast('O link PIX deve começar com https://.'); return; }
      settings.whatsappNumber = phone; settings.pixUrl = pixUrl; state.storeSettings = settings; writeState(state); renderStoreAdmin(); showToast('Links salvos.'); return;
    }
    if (form.id === 'recipe-form') {
      event.preventDefault(); const data = new FormData(form); const state = readState(); state.recipes = state.recipes || [];
      state.recipes.push({ nome: String(data.get('nome')).trim(), descricao: String(data.get('descricao')).trim() }); writeState(state); renderStoreAdmin(); showToast('Receita adicionada.');
    }
  }, true);

  const observer = new MutationObserver(() => {
    addAdminTab(); ensureProductPhotoControls();
    if (!settingsOpen) updateStoreAppearance();
  });
  observer.observe(document.querySelector('#app') || document.body, { childList: true, subtree: true });
  const navObserver = new MutationObserver(addAdminTab);
  navObserver.observe(document.querySelector('#navigation') || document.body, { childList: true, subtree: true });
  addAdminTab(); ensureProductPhotoControls(); updateStoreAppearance();
})();
