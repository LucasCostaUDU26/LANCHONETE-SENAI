(() => {
  'use strict';

  const STORE_KEY = 'senai-lanchonete-demo-v1';
  const MAX_IMAGE_BYTES = 2 * 1024 * 1024;
  const readStoreState = () => {
    try { return JSON.parse(localStorage.getItem(STORE_KEY) || '{}'); } catch { return {}; }
  };
  const writeStoreState = value => {
    try { localStorage.setItem(STORE_KEY, JSON.stringify(value)); return true; }
    catch { notify('Não foi possível salvar. Reduza o tamanho das imagens e tente novamente.'); return false; }
  };
  const notify = message => {
    const region = document.querySelector('#toast-region');
    if (!region) return;
    const item = document.createElement('div'); item.className = 'toast'; item.textContent = message;
    region.append(item); setTimeout(() => item.remove(), 3500);
  };
  const readAdmin = () => {
    try { return JSON.parse(sessionStorage.getItem('senai-user') || 'null')?.perfil === 'funcionario'; }
    catch { return false; }
  };
  const safeImageUrl = value => {
    try { const url = new URL(value, location.href); return ['https:', 'data:'].includes(url.protocol) && (url.protocol !== 'data:' || /^data:image\/(png|jpeg|webp|gif);base64,/i.test(value)) ? url.href : ''; }
    catch { return ''; }
  };

  function readImage(file, done) {
    if (!file) return;
    if (!/^image\/(png|jpeg|webp|gif)$/i.test(file.type) || file.size > MAX_IMAGE_BYTES) {
      notify('Use uma imagem PNG, JPG, WEBP ou GIF de até 2 MB.'); return;
    }
    const reader = new FileReader();
    reader.onerror = () => notify('Não foi possível ler essa imagem.');
    reader.onload = () => done(String(reader.result));
    reader.readAsDataURL(file);
  }

  function applyBranding() {
    const settings = readStoreState().storeSettings || {};
    const brand = document.querySelector('.brand');
    if (!brand) return;
    let logo = brand.querySelector('[data-store-logo]');
    const mark = brand.querySelector('.brand-mark');
    if (settings.logoImage) {
      if (!logo) { logo = document.createElement('img'); logo.dataset.storeLogo = 'true'; logo.alt = 'Logo da loja'; logo.className = 'store-logo'; mark?.replaceWith(logo); }
      logo.src = settings.logoImage;
      if (mark) mark.hidden = true;
    } else {
      logo?.remove();
      if (mark) { mark.hidden = false; mark.textContent = settings.logoText || 'SENAI'; }
    }
    if (settings.backgroundImage) {
      document.documentElement.style.setProperty('--store-background-image', `url("${settings.backgroundImage.replace(/["\\\n\r]/g, '')}")`);
      document.documentElement.dataset.storeBackground = 'true';
    } else {
      document.documentElement.style.removeProperty('--store-background-image');
      delete document.documentElement.dataset.storeBackground;
    }
    if (settings.backgroundColor) document.documentElement.style.setProperty('--store-background-color', settings.backgroundColor);
  }

  function addAdminPhotoControls() {
    if (!readAdmin()) return;
    const productForm = document.querySelector('#product-form');
    if (productForm && !productForm.querySelector('[data-product-web-image]')) {
      const field = document.createElement('div'); field.dataset.productWebImage = 'true'; field.className = 'image-admin-controls';
      field.innerHTML = '<label>Ou use o endereço da imagem <input type="url" name="productImageUrl" placeholder="https://…" inputmode="url"></label><label>Buscar foto na web <input type="search" name="productImageSearch" placeholder="Ex.: hambúrguer artesanal"></label><button class="button button-light" type="button" data-search-product-image>Buscar imagens</button><small>Escolha uma imagem com licença de uso adequada e cole o endereço HTTPS.</small>';
      productForm.append(field);
    }
    const appearance = document.querySelector('#store-settings-form');
    if (appearance && !appearance.querySelector('[data-logo-file]')) {
      const panel = document.createElement('div'); panel.className = 'image-admin-controls'; panel.innerHTML = '<label>Logo da loja <input type="file" accept="image/png,image/jpeg,image/webp,image/gif" data-logo-file></label><small>PNG com transparência funciona bem. Máximo de 2 MB.</small><img data-logo-preview alt="Prévia da logo" hidden class="admin-image-preview"><button class="button button-light" type="button" data-remove-logo>Remover logo</button>';
      appearance.insertBefore(panel, appearance.querySelector('button[type="submit"]'));
      const settings = readStoreState().storeSettings || {};
      if (settings.logoImage) { const image = panel.querySelector('[data-logo-preview]'); image.src = settings.logoImage; image.hidden = false; }
    }
    if (appearance && !appearance.querySelector('[data-background-download]')) {
      const settings = readStoreState().storeSettings || {};
      if (settings.backgroundImage) {
        const link = document.createElement('a'); link.className = 'button button-light'; link.dataset.backgroundDownload = 'true'; link.textContent = 'Baixar foto de fundo';
        link.href = safeImageUrl(settings.backgroundImage) || '#'; link.download = 'foto-de-fundo'; link.target = link.href.startsWith('https:') ? '_blank' : '';
        appearance.append(link);
      }
    }
  }

  function renderPhotoElements() {
    const state = readStoreState();
    const products = state.products || [];
    document.querySelectorAll('.product-card').forEach((card, index) => {
      const image = products[index]?.imagem;
      if (!image || !/^data:image\/(png|jpeg|webp|gif);base64,/i.test(image)) return;
      const art = card.querySelector('.product-art');
      if (!art || art.querySelector('img')) return;
      const category = art.querySelector('span'); art.textContent = '';
      const img = document.createElement('img'); img.src = image; img.alt = products[index].nome; img.loading = 'lazy';
      art.append(img); if (category) art.append(category);
    });
    document.querySelectorAll('.admin-product-icon').forEach((container, index) => {
      const image = products[index]?.imagem;
      if (!image || !/^data:image\/(png|jpeg|webp|gif);base64,/i.test(image) || container.querySelector('img')) return;
      container.textContent = ''; const img = document.createElement('img'); img.src = image; img.alt = products[index].nome; img.loading = 'lazy'; container.append(img);
    });
  }

  function localDateTimeAfter(minutes) {
    const date = new Date(Date.now() + minutes * 60000);
    date.setMinutes(date.getMinutes() - date.getTimezoneOffset());
    return date.toISOString().slice(0, 16);
  }

  function openGuestCheckout() {
    if (typeof cart === 'undefined' || !Object.keys(cart).length) return;
    if (document.querySelector('#guest-checkout-dialog')) return;
    const dialog = document.createElement('dialog'); dialog.id = 'guest-checkout-dialog'; dialog.className = 'dialog guest-checkout-dialog';
    dialog.innerHTML = `<form id="guest-checkout-form"><button class="dialog-close" type="button" data-close-guest aria-label="Fechar">×</button><p class="eyebrow">SEM CADASTRO</p><h2>Agende seu pedido</h2><p>Preencha só os dados necessários para a equipe confirmar o pedido.</p><label>Seu nome<input name="guestName" required maxlength="80" autocomplete="name" placeholder="Como podemos chamar você?"></label><label>Celular / WhatsApp<input name="guestPhone" required type="tel" inputmode="tel" maxlength="20" autocomplete="tel" placeholder="(55) 99999-9999"></label><label>E-mail (opcional)<input name="guestEmail" type="email" maxlength="254" autocomplete="email" placeholder="voce@exemplo.com"></label><label>Horário para retirada<input name="pickupAt" type="datetime-local" min="${localDateTimeAfter(0)}" value="${localDateTimeAfter(30)}" required></label><label>Forma de pagamento<select name="guestPayment"><option value="pix">PIX</option><option value="cartao">Cartão</option><option value="dinheiro">Pagar no balcão</option></select></label><label>Observações (opcional)<textarea name="guestNotes" rows="2" maxlength="200" placeholder="Ex.: sem cebola"></textarea></label><p class="hint">PIX e cartão são processados somente no link de pagamento oficial da loja. Não informe dados do cartão neste formulário.</p><button class="button button-primary full" type="submit">Confirmar pedido · ${typeof cartTotal === 'function' ? money(cartTotal()) : ''}</button></form>`;
    document.body.append(dialog); dialog.showModal();
    dialog.addEventListener('click', event => { if (event.target === dialog || event.target.closest('[data-close-guest]')) dialog.close(); });
    dialog.addEventListener('close', () => dialog.remove(), { once: true });
    dialog.querySelector('form').addEventListener('submit', event => {
      event.preventDefault();
      const form = event.currentTarget;
      const data = new FormData(form);
      const name = String(data.get('guestName') || '').trim();
      const phone = String(data.get('guestPhone') || '').trim();
      const digits = phone.replace(/\D/g, '');
      if (name.length < 2 || digits.length < 10 || digits.length > 15) { notify('Informe seu nome e um celular válido com DDD.'); return; }
      if (new Date(data.get('pickupAt')) <= new Date()) { notify('Escolha um horário futuro para retirada.'); return; }
      const items = Object.entries(cart).map(([id, quantity]) => {
        const product = state.products.find(item => String(item.id) === String(id));
        return product ? { produtoId: product.id, nome: product.nome, preco: product.preco, quantidade: quantity } : null;
      }).filter(Boolean);
      if (!items.length || items.some(item => state.products.find(p => String(p.id) === String(item.produtoId))?.estoque < item.quantidade)) { notify('Estoque alterado. Confira o carrinho e tente novamente.'); dialog.close(); if (typeof render === 'function') render(); return; }
      items.forEach(item => { const product = state.products.find(p => String(p.id) === String(item.produtoId)); product.estoque -= item.quantidade; });
      const order = { id: crypto.randomUUID(), codigo: Number(state.nextOrder || 1001), clienteNome: name, clienteEmail: String(data.get('guestEmail') || '').trim(), clienteTelefone: digits, agendadoPara: new Date(data.get('pickupAt')).toISOString(), itens: items, total: items.reduce((sum, item) => sum + item.preco * item.quantidade, 0), pagamento: data.get('guestPayment'), statusPagamento: data.get('guestPayment') === 'dinheiro' ? 'Pendente no balcão' : 'Aguardando pagamento', status: 'recebido', observacoes: String(data.get('guestNotes') || '').trim(), criadoEm: new Date().toISOString(), convidado: true };
      state.orders = state.orders || []; state.orders.push(order); state.nextOrder = order.codigo + 1; cart = {};
      if (!writeStoreState(state)) { items.forEach(item => { const product = state.products.find(p => String(p.id) === String(item.produtoId)); if (product) product.estoque += item.quantidade; }); return; }
      if (typeof save === 'function') save();
      dialog.close(); if (typeof render === 'function') render();
      const settings = state.storeSettings || {};
      const when = new Date(order.agendadoPara).toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' });
      let message = `Pedido #${order.codigo} agendado para ${when}. A equipe confirmará pelo WhatsApp.`;
      const paymentUrl = safeImageUrl(settings.pixUrl || '');
      if (order.pagamento !== 'dinheiro' && paymentUrl && paymentUrl.startsWith('https:')) {
        window.open(paymentUrl, '_blank', 'noopener,noreferrer'); message += ' O link de pagamento da loja foi aberto em outra aba.';
      } else if (order.pagamento !== 'dinheiro') message += ' Combine o pagamento com a loja antes da retirada.';
      if (settings.whatsappNumber) {
        const text = `Olá, sou ${name}. Agendei o pedido #${order.codigo} para ${when}. Total ${money(order.total)}.`;
        const link = `https://wa.me/${encodeURIComponent(String(settings.whatsappNumber).replace(/\D/g, ''))}?text=${encodeURIComponent(text)}`;
        window.open(link, '_blank', 'noopener,noreferrer');
      }
      notify(message);
    });
  }

  document.addEventListener('click', event => {
    const checkout = event.target.closest('[data-action="checkout"]');
    if (checkout) { event.preventDefault(); event.stopImmediatePropagation(); openGuestCheckout(); return; }
    const productSearch = event.target.closest('[data-search-product-image]');
    if (productSearch) {
      const query = document.querySelector('[name="productImageSearch"]')?.value.trim();
      if (!query) { notify('Digite o nome do produto que deseja buscar.'); return; }
      window.open(`https://www.google.com/search?tbm=isch&q=${encodeURIComponent(query)}`, '_blank', 'noopener,noreferrer');
    }
    if (event.target.closest('[data-remove-logo]') && readAdmin()) {
      const state = readStoreState(); state.storeSettings = { ...(state.storeSettings || {}), logoImage: '' };
      if (writeStoreState(state)) { applyBranding(); notify('Logo removida.'); }
    }
  }, true);

  document.addEventListener('change', event => {
    if (event.target.matches('[data-logo-file]')) {
      const file = event.target.files?.[0];
      readImage(file, image => {
        const state = readStoreState(); state.storeSettings = { ...(state.storeSettings || {}), logoImage: image };
        if (writeStoreState(state)) { const preview = document.querySelector('[data-logo-preview]'); if (preview) { preview.src = image; preview.hidden = false; } applyBranding(); notify('Logo salva.'); }
      });
    }
  });

  document.addEventListener('submit', event => {
    const form = event.target;
    if (!readAdmin()) return;
    if (form.id === 'product-form') {
      const url = String(new FormData(form).get('productImageUrl') || '').trim();
      if (!url) return;
      const parsed = safeImageUrl(url);
      if (!parsed || !parsed.startsWith('https:')) { event.preventDefault(); event.stopImmediatePropagation(); notify('Informe um endereço HTTPS válido para a foto.'); return; }
      const image = form.querySelector('[name="imagem"]'); if (image) image.value = parsed;
    }
  }, true);

  document.addEventListener('submit', event => {
    if (event.target.id !== 'store-settings-form' || !readAdmin()) return;
    const file = event.target.querySelector('[data-logo-file]')?.files?.[0];
    if (!file) return;
    event.preventDefault();
    readImage(file, image => {
      const state = readStoreState(); state.storeSettings = { ...(state.storeSettings || {}), logoImage: image };
      if (writeStoreState(state)) { applyBranding(); notify('Logo e aparência salvas.'); }
    });
  });

  const observer = new MutationObserver(() => { addAdminPhotoControls(); renderPhotoElements(); applyBranding(); });
  observer.observe(document.querySelector('#app') || document.body, { childList: true, subtree: true });
  document.addEventListener('DOMContentLoaded', () => { addAdminPhotoControls(); applyBranding(); });
  addAdminPhotoControls(); applyBranding();
  const style = document.createElement('style');
  style.textContent = `:root[data-store-background="true"] body{background-color:var(--store-background-color,#f4f6f9)}:root[data-store-background="true"] #app{background-color:transparent!important;background-image:linear-gradient(rgba(255,255,255,.82),rgba(255,255,255,.82)),var(--store-background-image)!important;background-size:cover;background-position:center;background-attachment:fixed}.store-logo{width:48px;height:48px;object-fit:contain;border-radius:12px}.product-art img{width:100%;height:100%;object-fit:cover;border-radius:18px}.admin-product-icon img{width:52px;height:52px;object-fit:cover;border-radius:12px}.admin-image-preview{display:block;max-width:140px;max-height:100px;object-fit:contain;border-radius:12px;margin:8px 0}.image-admin-controls{display:grid;gap:12px;margin-top:12px}.guest-checkout-dialog{width:min(520px,calc(100vw - 32px));max-height:90vh;overflow:auto}.guest-checkout-dialog form{display:grid;gap:12px}.guest-checkout-dialog h2{margin:0}.guest-checkout-dialog label{display:grid;gap:6px}.guest-checkout-dialog input,.guest-checkout-dialog select,.guest-checkout-dialog textarea{width:100%;padding:12px;border:1px solid #dfe5ec;border-radius:10px;font:inherit}.guest-checkout-dialog .hint{margin:0}`;
  document.head.append(style);
})();
