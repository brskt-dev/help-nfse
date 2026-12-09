import { BreakpointObserver } from '@angular/cdk/layout';
import { Component, computed, DestroyRef, inject, OnInit, signal, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatSidenav, MatSidenavModule } from '@angular/material/sidenav';
import { MatTooltipModule } from '@angular/material/tooltip';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';
import { Api } from '../core/api';
import { Auth } from '../core/auth';
import { competenciaAtual, dataHoraBr } from '../core/formato';
import { Sistema } from '../core/modelos';
import { AlterarSenhaDialog } from './alterar-senha';

@Component({
  selector: 'app-shell',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatButtonModule,
    MatIconModule,
    MatMenuModule,
    MatSidenavModule,
    MatTooltipModule,
  ],
  template: `
    <mat-sidenav-container class="estrutura">
      <mat-sidenav #nav class="lateral" [mode]="movel() ? 'over' : 'side'" [opened]="!movel()">
        <div class="marca">
          <span class="logo"><mat-icon>receipt_long</mat-icon></span>
          <span>help-nfse</span>
        </div>

        <nav aria-label="Navegação principal">
          <div class="grupo">Emissão</div>
          <a [routerLink]="linkAtual()" [class.ativo]="naCompetencia()" (click)="fecharSeMovel()">
            <mat-icon>calendar_month</mat-icon><span>Notas do mês</span>
          </a>
          <a routerLink="/historico" routerLinkActive="ativo" (click)="fecharSeMovel()">
            <mat-icon>history</mat-icon><span>Histórico</span>
          </a>

          <div class="grupo">Cadastros</div>
          <a routerLink="/clientes" routerLinkActive="ativo" (click)="fecharSeMovel()">
            <mat-icon>group</mat-icon><span>Clientes</span>
          </a>
          <a routerLink="/servicos" routerLinkActive="ativo" (click)="fecharSeMovel()">
            <mat-icon>design_services</mat-icon><span>Serviços</span>
          </a>
          <a routerLink="/recorrencias" routerLinkActive="ativo" (click)="fecharSeMovel()">
            <mat-icon>event_repeat</mat-icon><span>Recorrências</span>
          </a>

          <div class="grupo">Configuração</div>
          <a routerLink="/emissor" routerLinkActive="ativo" (click)="fecharSeMovel()">
            <mat-icon>storefront</mat-icon><span>Emissor</span>
          </a>
        </nav>

        <div class="rodape">
          @if (sistema(); as s) {
            @let w = s.workers[0];
            <div
              class="worker"
              [class.ok]="w?.ativo"
              [matTooltip]="w ? 'Último sinal: ' + dataHora(w.ultimoSinal) : 'O worker nunca se conectou.'"
              matTooltipPosition="right"
            >
              <span class="ponto"></span>
              {{ w?.ativo ? 'Processamento ativo' : 'Processamento sem sinal' }}
            </div>
          }
          <button class="usuario" [matMenuTriggerFor]="menu" aria-label="Conta">
            <span class="avatar">{{ inicial() }}</span>
            <span class="email">{{ auth.sessao()?.email }}</span>
            <mat-icon class="i-18">unfold_more</mat-icon>
          </button>
          <mat-menu #menu="matMenu" yPosition="above">
            <button mat-menu-item (click)="alterarSenha()"><mat-icon>key</mat-icon> Alterar senha</button>
            <button mat-menu-item (click)="sair()"><mat-icon>logout</mat-icon> Sair</button>
          </mat-menu>
        </div>
      </mat-sidenav>

      <mat-sidenav-content class="conteudo-principal">
        @if (movel()) {
          <header class="topo-movel">
            <button mat-icon-button (click)="nav.open()" aria-label="Abrir menu"><mat-icon>menu</mat-icon></button>
            <span class="marca-movel">help-nfse</span>
          </header>
        }
        <router-outlet />
      </mat-sidenav-content>
    </mat-sidenav-container>
  `,
  styles: `
    .estrutura {
      height: calc(100dvh - var(--altura-aviso));
    }
    .lateral {
      width: 232px;
      display: flex;
      flex-direction: column;
      border-right: 1px solid var(--borda);
    }
    :host ::ng-deep .lateral .mat-drawer-inner-container {
      display: flex;
      flex-direction: column;
    }
    .marca {
      display: flex;
      align-items: center;
      gap: 10px;
      padding: 18px 20px 14px;
      font-weight: 600;
      font-size: 15px;
      letter-spacing: -0.01em;
      .logo {
        display: grid;
        place-items: center;
        width: 28px;
        height: 28px;
        border-radius: 7px;
        background: var(--primaria);
        color: #fff;
        .mat-icon {
          font-size: 17px;
          width: 17px;
          height: 17px;
        }
      }
    }
    nav {
      display: flex;
      flex-direction: column;
      gap: 2px;
      padding: 4px 12px;
      flex: 1;
      overflow-y: auto;
      .grupo {
        padding: 16px 10px 6px;
        font-size: 11.5px;
        font-weight: 600;
        letter-spacing: 0.02em;
        text-transform: uppercase;
        color: var(--texto-3);
      }
      a {
        display: flex;
        align-items: center;
        gap: 10px;
        height: 36px;
        padding: 0 10px;
        border-radius: 7px;
        color: var(--texto-2);
        text-decoration: none;
        font-weight: 500;
        .mat-icon {
          font-size: 20px;
          width: 20px;
          height: 20px;
          color: var(--texto-3);
        }
        &:hover {
          background: var(--fundo-2);
          color: var(--texto);
        }
        &.ativo {
          background: var(--primaria-suave);
          color: var(--primaria-forte);
          .mat-icon {
            color: var(--primaria);
          }
        }
        &:focus-visible {
          outline: 2px solid var(--primaria);
          outline-offset: -2px;
        }
      }
    }
    .rodape {
      padding: 12px;
      border-top: 1px solid var(--borda);
      display: flex;
      flex-direction: column;
      gap: 6px;
    }
    .worker {
      display: flex;
      align-items: center;
      gap: 8px;
      padding: 4px 10px;
      font-size: 12px;
      color: var(--erro);
      .ponto {
        width: 7px;
        height: 7px;
        border-radius: 50%;
        background: currentColor;
        box-shadow: 0 0 0 3px rgba(192, 38, 45, 0.15);
      }
      &.ok {
        color: var(--texto-2);
        .ponto {
          background: #17b26a;
          box-shadow: 0 0 0 3px rgba(23, 178, 106, 0.18);
        }
      }
    }
    .usuario {
      display: flex;
      align-items: center;
      gap: 10px;
      width: 100%;
      padding: 6px 8px;
      border: 0;
      border-radius: 8px;
      background: transparent;
      font: inherit;
      color: var(--texto);
      cursor: pointer;
      text-align: left;
      &:hover {
        background: var(--fundo-2);
      }
      .avatar {
        display: grid;
        place-items: center;
        width: 28px;
        height: 28px;
        border-radius: 50%;
        background: var(--fundo-2);
        border: 1px solid var(--borda);
        font-size: 12px;
        font-weight: 600;
        color: var(--texto-2);
        text-transform: uppercase;
      }
      .email {
        flex: 1;
        min-width: 0;
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
        font-size: 13px;
      }
      .mat-icon {
        color: var(--texto-3);
      }
    }
    .topo-movel {
      position: sticky;
      top: 0;
      z-index: 5;
      display: flex;
      align-items: center;
      gap: 4px;
      height: 52px;
      padding: 0 8px;
      background: #fff;
      border-bottom: 1px solid var(--borda);
      .marca-movel {
        font-weight: 600;
      }
    }
  `,
})
export class Shell implements OnInit {
  protected readonly auth = inject(Auth);
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly dialog = inject(MatDialog);
  private readonly nav = viewChild.required<MatSidenav>('nav');
  protected readonly sistema = signal<Sistema | null>(null);
  protected readonly dataHora = dataHoraBr;
  protected readonly movel = toSignal(
    inject(BreakpointObserver)
      .observe('(max-width: 960px)')
      .pipe(map((r) => r.matches)),
    { initialValue: false },
  );
  private readonly url = toSignal(
    this.router.events.pipe(
      filter((e) => e instanceof NavigationEnd),
      map((e) => (e as NavigationEnd).urlAfterRedirects),
    ),
    { initialValue: this.router.url },
  );
  protected readonly naCompetencia = computed(() => this.url().startsWith('/competencias'));
  protected readonly inicial = computed(() => (this.auth.sessao()?.email ?? '?').charAt(0));

  constructor() {
    const id = setInterval(() => this.carregarSistema(), 15000);
    inject(DestroyRef).onDestroy(() => clearInterval(id));
  }

  ngOnInit(): void {
    this.carregarSistema();
  }

  protected linkAtual(): unknown[] {
    const { ano, mes } = competenciaAtual();
    return ['/competencias', ano, mes];
  }

  protected fecharSeMovel(): void {
    if (this.movel()) void this.nav().close();
  }

  private carregarSistema(): void {
    this.api.sistema().subscribe({ next: (s) => this.sistema.set(s), error: () => {} });
  }

  protected alterarSenha(): void {
    this.dialog.open(AlterarSenhaDialog, { width: '440px' });
  }

  protected async sair(): Promise<void> {
    await this.auth.sair();
    await this.router.navigateByUrl('/login');
  }
}
