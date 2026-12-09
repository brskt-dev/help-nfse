import { Component, inject, OnInit, signal } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { Api } from '../../core/api';
import { brl, rotuloCompetencia } from '../../core/formato';
import { CompetenciaResumo, SituacaoNota } from '../../core/modelos';
import { ROTULO_SITUACAO } from '../../core/rotulos';

@Component({
  selector: 'app-historico',
  imports: [RouterLink, MatIconModule, MatProgressBarModule],
  template: `
    <div class="pagina">
      <header class="cabecalho-pagina">
        <div class="titulos">
          <h1>Histórico</h1>
          <p class="subtitulo">Meses de emissão já abertos. Abra um mês para ver as notas, tentativas e documentos.</p>
        </div>
      </header>
      <div class="cartao">
        @if (carregando()) {
          <mat-progress-bar mode="indeterminate" />
        }
        @if (lista().length) {
          <div class="tabela-wrap">
            <table class="tabela">
              <thead>
                <tr>
                  <th>Mês de emissão</th>
                  <th class="num">Notas</th>
                  <th>Situação</th>
                  <th class="num">Total emitido</th>
                  <th class="fim"><span class="cdk-visually-hidden">Abrir</span></th>
                </tr>
              </thead>
              <tbody>
                @for (c of lista(); track c.id) {
                  <tr class="clicavel">
                    <td><a class="link-linha" [routerLink]="['/competencias', c.ano, c.mes]">{{ rotulo(c.ano, c.mes) }}</a></td>
                    <td class="num">{{ c.quantidade }}</td>
                    <td>
                      <div class="chips">
                        @for (r of c.resumo; track r.situacao) {
                          <span class="situacao s-{{ r.situacao }}">{{ rotuloSituacao[r.situacao] }} · {{ r.quantidade }}</span>
                        }
                      </div>
                    </td>
                    <td class="num"><strong>{{ brl(c.totalEmitido) }}</strong></td>
                    <td class="fim"><mat-icon class="i-20">chevron_right</mat-icon></td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        } @else if (!carregando()) {
          <div class="estado-vazio">
            <span class="icone"><mat-icon>history</mat-icon></span>
            <h3>Nenhum mês aberto ainda</h3>
            <p>Os meses aparecem aqui depois de abertos na tela de notas do mês.</p>
          </div>
        }
      </div>
    </div>
  `,
  styles: `
    .chips {
      display: flex;
      gap: 4px;
      flex-wrap: wrap;
    }
    strong {
      font-weight: 500;
    }
  `,
})
export class HistoricoPagina implements OnInit {
  private readonly api = inject(Api);
  protected readonly lista = signal<CompetenciaResumo[]>([]);
  protected readonly carregando = signal(true);
  protected readonly brl = brl;
  protected readonly rotulo = rotuloCompetencia;
  protected readonly rotuloSituacao: Record<SituacaoNota, string> = ROTULO_SITUACAO;

  ngOnInit(): void {
    this.api.competencias().subscribe({
      next: (l) => {
        this.lista.set(l);
        this.carregando.set(false);
      },
      error: () => this.carregando.set(false),
    });
  }
}
