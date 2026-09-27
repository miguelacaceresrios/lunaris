<script lang="ts">
  import { photoCredits } from '../lib/credits'
</script>

<div class="page-head">
  <h1>Créditos de las fotos</h1>
</div>
<p class="muted credits-intro">
  Las fotos de esta tienda de demostración vienen de StockSnap.io y están liberadas bajo CC0, así que no
  exigen atribución. Aun así, gracias a quienes las tomaron.
</p>

<ul class="credits">
  {#each photoCredits as c (c.file)}
    <li>
      <img src={c.file} alt="" loading="lazy" />
      <div>
        <a href={c.source} target="_blank" rel="noopener noreferrer">{c.title}</a>
        <p class="muted small">{c.author} · {c.license}</p>
      </div>
    </li>
  {/each}
</ul>
