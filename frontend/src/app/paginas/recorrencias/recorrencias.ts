import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink } from '@angular/router';
import { Api } from '../../core/api';
import { documento } from '../../core/formato';
import { RecorrenciaResumo, temCampo } from '../../core/modelos';

@Component({
  selector: 'app-recorrencias',
  imports: [FormsModule, RouterLink, MatButtonModule, MatIconModule, MatProgressBarModule, MatTooltipModule],
  template: `
    <div class="pagina">
      <header class="cabecalho-pagina">
        <div class="titulos">
          <h1>Recorrências</h1>
          <p class="subtitulo">Cada recorrência gera uma nota por mês: cliente + serviço, com o valor preenchido mês a mês.</p>
        </div>
        <div class="acoes">
          <a mat-flat-button routerLink="/recorrencias/nova"><mat-icon>add</mat-icon> Nova recorrência</a>
        </div>
      </header>

      <div class="barra-filtros">
        <label class="com-prefixo busca">
          <mat-icon class="prefixo">search</mat-icon>
          <input class="ctl" placeholder="Buscar cliente, serviço ou descrição" aria-label="Buscar recorrências" [ngModel]="busca()" (ngModelChange)="busca.set($event)" />
        </label>
        <div class="segmentos" role="group" aria-label="Filtrar recorrências">
          <button [class.ativo]="filtro() === 'ativas'" (click)="filtro.set('ativas')">Ativas <span class="qtd">{{ ativas() }}</span></button>
          <button [class.ativo]="filtro() === 'inativas'" (click)="filtro.set('inativas')">
            Inativas <span class="qtd">{{ lista().length - ativas() }}</span>
          </button>
          <button [class.ativo]="filtro() === 'todas'" (click)="filtro.set('todas')">Todas</button>
        </div>
      </div>

      <div class="cartao">
        @if (carregando()) {
          <mat-progress-bar mode="indeterminate" />
        }
        @if (filtradas().length) {
          <div class="tabela-wrap">
            <table class="tabela">
              <thead>
                <tr>
                  <th>Recorrência</th>
                  <th>Serviço</th>
                  <th>Mês do serviço</th>
                  <th>Revisar todo mês</th>
                  <th class="fim"><span class="cdk-visually-hidden">Abrir</span></th>
                </tr>
              </thead>
              <tbody>
                @for (r of filtradas(); track r.id) {
                  <tr class="clicavel" [class.inativa]="!r.ativa">
                    <td>
                      <div class="nome">
                        <a class="link-linha" [routerLink]="['/recorrencias', r.id]">{{ r.identificacao }}</a>
                        @if (!r.ativa) {
                          <span class="etiqueta">Inativa</span>
                        }
                      </div>
                      <div class="secundario">{{ r.tomadorNome }} · <span class="nums">{{ doc(r.tomadorDocumento) }}</span></div>
                    </td>
                    <td class="servico">
                      <div>{{ r.servicoNome || '—' }}</div>
                      <div class="secundario descricao" [title]="r.descricao">{{ r.descricao }}</div>
                    </td>
                    <td class="secundario">{{ r.referenciaServico === 'MesmoMes' ? 'Mesmo mês' : 'Mês anterior' }}</td>
                    <td>
                      <div class="marcas">
                        <span class="etiqueta">Valor</span>
                        @if (temCampo(r.camposVariaveis, 'Descricao')) {
                          <span class="etiqueta">Descrição</span>
                        }
                        @if (temCampo(r.camposVariaveis, 'InformacoesComplementares')) {
                          <span class="etiqueta">Inf. complementares</span>
                        }
                      </div>
                    </td>
                    <td class="fim"><mat-icon class="i-20">chevron_right</mat-icon></td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        } @else if (!carregando()) {
          <div class="estado-vazio">
            <span class="icone"><mat-icon>event_repeat</mat-icon></span>
            @if (busca() || filtro() !== 'ativas') {
              <h3>Nenhuma recorrência encontrada</h3>
              <p>Ajuste a busca ou o filtro.</p>
            } @else {
              <h3>Nenhuma recorrência ativa</h3>
              <p>Crie uma recorrência para cada nota que se repete todo mês.</p>
              <a mat-flat-button routerLink="/recorrencias/nova"><mat-icon>add</mat-icon> Nova recorrência</a>
            }
          </div>
        }
      </div>
    </div>
  `,
  styles: `
    .nome {
      display: flex;
      align-items: center;
      gap: 8px;
    }
    .servico {
      max-width: 360px;
      .descricao {
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
      }
    }
    .marcas {
      display: flex;
      gap: 4px;
      flex-wrap: wrap;
    }
    tr.inativa td:not(.fim) {
      opacity: 0.55;
    }
  `,
})
export class RecorrenciasPagina implements OnInit {
  private readonly api = inject(Api);
  protected readonly lista = signal<RecorrenciaResumo[]>([]);
  protected readonly carregando = signal(true);
  protected readonly busca = signal('');
  protected readonly filtro = signal<'ativas' | 'inativas' | 'todas'>('ativas');
  protected readonly doc = documento;
  protected readonly temCampo = temCampo;
  protected readonly ativas = computed(() => this.lista().filter((r) => r.ativa).length);
  protected readonly filtradas = computed(() => {
    const b = this.busca().trim().toLowerCase();
    const f = this.filtro();
    return this.lista().filter(
      (r) =>
        (f === 'todas' || (f === 'ativas') === r.ativa) &&
        (!b || `${r.identificacao} ${r.tomadorNome} ${r.tomadorDocumento} ${r.servicoNome ?? ''} ${r.descricao}`.toLowerCase().includes(b)),
    );
  });

  ngOnInit(): void {
    this.api.recorrencias(true).subscribe({
      next: (l) => {
        this.lista.set(l);
        this.carregando.set(false);
      },
      error: () => this.carregando.set(false),
    });
  }
}
