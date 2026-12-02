import {
  query as sdkQuery,
  type Options,
  type Query,
  type SDKMessage,
  type SDKUserMessage,
} from '@anthropic-ai/claude-agent-sdk';
import type { PrewarmMessage, ServicePlan, SidecarToPlugin, UserMessage, WorkMode } from '../ipc/protocol.js';
import { applyUserConfirmation, confirmationError, createdHandles, isConfirmation, newlyAffected, planLayersOf, refusedForConfirmation, windowChanged, type GateState } from './confirmation.js';
import { resetTraceViews } from '../tools/trace.js';
import { toSdkUserMessage } from './content.js';
import type { ToolBridge } from '../tools/common.js';
import { MCP_SERVER_NAME, createCadServer } from '../tools/index.js';
import { InputQueue } from './inputQueue.js';
import { SKILLS_PLUGIN_NAME, enabledSkills, librarySkills, prepareSkillsPlugin, skillsForPlan } from './skills.js';
import { systemPromptFor } from './systemPrompt.js';
import { language, setLanguage, tr } from '../i18n.js';

export type QueryFn = typeof sdkQuery;

export interface SessionConfig {
  emit: (msg: SidecarToPlugin) => void;
  bridge: ToolBridge;
  version: string;
  workDir: string;
  skillsDir?: string;
  model?: string;
  fallbackModel?: string;
  /** Effort level (low | medium | high | xhigh | max); undefined = model default. */
  effort?: string;
  log: (msg: string) => void;
  /** Called when the user cancels: pending tool calls must be failed. */
  onCancel?: () => void;
  /** Injection point for tests. */
  queryFn?: QueryFn;
  /**
   * Nâng cấp đợt F4: only ALWAYS_LOADED_TOOLS in full, the rest behind ToolSearch (default true). false = the way back
   * (Test & sửa đợt F4): every tool in full, no ToolSearch, exactly the tool set of before F4 (deferToolsEnabled).
   */
  deferTools?: boolean;
}

/**
 * Test & sửa đợt F4: the switch-off of the deferred tools, without a new build: the environment variable
 * CLAUDECAD_DEFER_TOOLS=0 (or false / off), or an empty file "tool-search-off" in %LocalAppData%\ClaudeCAD.
 */
export const DEFER_OFF_FILE = 'tool-search-off';
export function deferToolsEnabled(env: Record<string, string | undefined>, offFileExists: boolean): boolean {
  const v = (env.CLAUDECAD_DEFER_TOOLS ?? '').trim().toLowerCase();
  if (v === '0' || v === 'false' || v === 'off' || v === 'no') return false;
  return !offFileExists;
}

/**
 * Nâng cấp đợt F4: the prewarmed Claude process. A process that ends while waiting is started again after RetryMs,
 * at most MaxRestarts times in a row without a turn (a broken install does not loop forever).
 */
export const PREWARM = { RetryMs: 5000, MaxRestarts: 3 } as const;

/** Nâng cấp đợt F4: Claude Code's tool search, always on (deferred tools listed by name, ToolSearch loads them). */
export const TOOL_SEARCH = 'true';

/** Built-in Claude Code tools we never want in a CAD session (spec §5). */
export const DISALLOWED_BUILTINS = [
  'Bash', 'BashOutput', 'KillShell', 'Write', 'Edit', 'MultiEdit', 'NotebookEdit',
  'WebSearch', 'WebFetch', 'Glob', 'Grep', 'Task', 'Agent', 'TodoWrite',
  'ExitPlanMode', 'EnterPlanMode', 'AskUserQuestion', 'SlashCommand', 'Workflow', 'Monitor',
];

const ERROR_TEXT: Record<string, string> = {
  authentication_failed: 'Chưa đăng nhập Claude. Bấm nút "Đăng nhập Claude" bên dưới và đăng nhập tài khoản Pro/Max trên trình duyệt (hoặc đặt biến môi trường ANTHROPIC_API_KEY).',
  oauth_org_not_allowed: 'Tài khoản Claude này không được phép dùng Claude Code.',
  billing_error: 'Lỗi thanh toán / hết hạn mức tài khoản Claude.',
  rate_limit: 'Đã chạm giới hạn sử dụng của gói Claude. Đợi một lúc rồi thử lại.',
  overloaded: 'Máy chủ Claude đang quá tải, thử lại sau ít phút.',
  model_not_found: 'Model không khả dụng với tài khoản này. Đặt CLAUDECAD_MODEL sang model khác (ví dụ claude-sonnet-5-5).',
  max_output_tokens: 'Câu trả lời quá dài và bị cắt.',
  account_on_hold: 'Tài khoản Claude đang bị tạm khóa. Đăng nhập claude.ai để xem chi tiết, hoặc đổi tài khoản trong ⚙ ▸ Tài khoản AI.',
  verification_required: 'Tài khoản Claude cần xác minh. Đăng nhập claude.ai trên trình duyệt để hoàn tất, rồi thử lại.',
  server_error: 'Máy chủ Claude gặp lỗi tạm thời, thử lại sau ít phút.',
  invalid_request: 'Yêu cầu gửi tới Claude không hợp lệ (có thể do ảnh hoặc tệp đính kèm quá lớn). Bớt tệp đính kèm rồi thử lại.',
  cloud_credential_error: 'Lỗi thông tin xác thực của nhà cung cấp đám mây cấu hình cho Claude.',
  unknown: 'Claude gặp lỗi không rõ nguyên nhân. Thử lại; nếu lặp lại, bấm ⚙ ▸ Gửi báo cáo lỗi.',
};

/**
 * One continuous Agent SDK conversation per chat window (spec §5): streaming
 * input keeps multi-turn context; New chat closes it and starts a fresh one.
 */
/** Nâng cấp đợt I3: added to a result that used default numbers without an approved parameter plan (see remindParameterPlan). */
export const PARAMETER_PLAN_REMINDER =
  'PARAMETER PLAN: this call used default numbers (numbers_used) and no parameter plan was approved in this turn. In your answer list those numbers ' +
  'with their sources as numbers_used gives them, and ask the user whether to change any. Next time show propose_plan with parameters before such a call.';

export class AgentSession {
  private q?: Query;
  private input?: InputQueue<SDKUserMessage>;
  private generation = 0;
  private turnActive = false;
  private cancelRequested = false;
  private textBlockOpen = false;
  private sessionId?: string;
  private initInfo = '';
  private lastUser = '';
  private lastConfirm?: 'yes' | 'no';
  /**
   * Confirmation cards shown in this session (id → handles, upper case; the last 50) and the handles of the card
   * whose Đồng ý button started this turn (C2, 12/11/2026: the only way to unlock changes of older 3D solids).
   */
  private readonly cards = new Map<string, string[]>();
  private lastCardId?: string;
  private cardConfirmed?: Set<string>;
  /**
   * Nâng cấp đợt A, layer names of build_3d_from_plan (confirmation.ts, unconfirmedPlanLayers), all per conversation:
   * the texts of the cards shown (by id, and those of the running turn), the text the current message answers, the
   * user's messages, and the layers the user already approved (upper case).
   */
  private readonly cardTexts = new Map<string, string>();
  private askTextThisTurn: string[] = [];
  private askedText = '';
  private userTexts: string[] = [];
  private planLayersOk = new Set<string>();
  /** Message of the running turn, re-sent once if resuming an old session fails. */
  private pending?: UserMessage;
  private resuming = false;
  private gotInit = false;
  /** Results still expected from turns abandoned by the plugin (forced end after Stop). */
  private staleResults = 0;
  private reloadPending = false;
  private turnId?: string;
  private readonly defaultModel?: string;
  // confirmation gate (see confirmation.ts): Claude asked something in the turn being answered,
  // and how many existing objects this turn changed / removed so far
  private turnAsked = false;
  private answersQuestion = false;
  /** Existing objects this turn changed / removed, and objects it created (distinct handles). */
  private touchedThisTurn = new Set<string>();
  private createdThisTurn = new Set<string>();
  /** The turn produced text (a turn without any, e.g. one that hit the usage limit, answered nothing). */
  private turnHadText = false;
  private lastPlan?: 'approved' | 'approved_numbers';
  /** KTI-19: the last card of the turn was a parameter plan (a typed yes in the next message approves it); per turn and kept for the next. */
  private paramCardThisTurn = false;
  private paramCardAsked = false;
  /** Nâng cấp đợt I3: ⚙ "Luôn hỏi kế hoạch thông số" (on unless the message says off). */
  private paramPlanOn = true;
  /** The turn's assistant.error code (already shown in Vietnamese, with its own card). */
  private turnErrorCode?: string;
  // next-step buttons: Claude called suggest_next_steps this turn → the SDK's predicted prompt is not shown too
  private toolSuggested = false;
  private suggestionsOn = true;
  // skills per chat: the list the palette sent (undefined = an older plugin → skills.json), the list the
  // running Claude process was started with, and the list of the previous message of this conversation
  private chatSkills?: string[];
  private loadedSkillsKey?: string;
  private lastSentSkills?: string[];
  /** Skills last sent per conversation: the "−" / "+" note survives a switch to another drawing and back. */
  private readonly skillsBySession = new Map<string, string[]>();
  // service plan of this machine (2D / 3D / Full) and its tools, from the palette (undefined = an older plugin:
  // every tool); the tool list is fixed when a Claude process starts, so a changed plan restarts it (resumed)
  private servicePlan?: ServicePlan;
  // F1: the 2D / 3D work mode of a Full machine (undefined = no mode limits the chat)
  private workMode?: WorkMode;
  private planTools?: string[];
  private loadedPlanKey?: string;
  // F4: the palette asked for a prewarmed process; the running one was started by prewarm and had no turn yet
  private prewarmWanted = false;
  private prewarmOnly = false;
  private prewarmRestarts = 0;
  private prewarmTimer?: ReturnType<typeof setTimeout>;

  /** Test & sửa đợt F4: false = the switch-off (every tool in full, as before F4). */
  get deferTools(): boolean {
    return this.cfg.deferTools !== false && this.paletteDefer;
  }

  // nâng cấp đợt F5: ⚙ "Nạp gọn lệnh" of the palette (sent with every message / prewarm); the switch-off of F4 wins
  private paletteDefer = true;

  /** A message / prewarm with another ⚙ "Nạp gọn lệnh": the running process restarts (resumed) at the next message. */
  private applyPaletteDefer(context: { defer_tools?: false } | undefined): void {
    const want = context?.defer_tools !== false;
    if (want === this.paletteDefer) return;
    if (this.q && this.cfg.deferTools !== false) this.closeQuery();
    this.paletteDefer = want;
  }

  constructor(private readonly cfg: SessionConfig) {
    this.defaultModel = cfg.model;
  }

  get busy(): boolean {
    return this.turnActive;
  }

  /** Text of the user message of the current/last turn (used by the confirmation gate). */
  get lastUserText(): string {
    return this.lastUser;
  }

  /** True when the current turn was started by the "Đồng ý" button of a confirmation card. */
  get lastUserConfirmed(): boolean {
    return this.lastConfirm === 'yes';
  }

  /**
   * Confirmation gate for a tool call of the running turn: an error text for Claude when the call must
   * be confirmed first (the count is cumulative over the turn), otherwise undefined (and the call is counted).
   */
  gate(tool: string, params: Record<string, unknown>): string | undefined {
    const g = this.gateState();
    const err = confirmationError(tool, params, g);
    if (err) {
      this.turnAsked = true; // Claude now asks: the user's next "đồng ý" answers it
      return err;
    }
    for (const h of newlyAffected(tool, params, g)) this.touchedThisTurn.add(h);
    // layers the user named or approved for this build stay approved in this conversation (storey 2 does not ask again)
    for (const l of planLayersOf(tool, params)) this.planLayersOk.add(l.toUpperCase());
    return undefined;
  }

  private gateState(): GateState {
    return {
      userText: this.lastUser,
      answersQuestion: this.answersQuestion,
      confirmedByButton: this.lastConfirm === 'yes' || this.lastPlan === 'approved' || this.lastPlan === 'approved_numbers',
      cardConfirmed: this.cardConfirmed,
      touched: this.touchedThisTurn,
      created: this.createdThisTurn,
      askedText: this.askedText,
      userTexts: this.userTexts,
      planLayersOk: this.planLayersOk,
    };
  }

  /** A card shown by request_confirmation (called from the tool's palette message): its handles and text, for its Đồng ý button. */
  cardShown(id: string, handles?: readonly string[], text?: string): void {
    this.cards.set(id, (handles ?? []).filter((h) => typeof h === 'string').map((h) => h.toUpperCase()));
    this.lastCardId = id;
    while (this.cards.size > 50) this.cards.delete(this.cards.keys().next().value as string);
    if (typeof text === 'string' && text) {
      this.cardTexts.set(id, text);
      while (this.cardTexts.size > 50) this.cardTexts.delete(this.cardTexts.keys().next().value as string);
      this.askShown(text);
    }
  }

  /** What a card of the running turn asks (confirmation card or plan card): the user's next yes is a yes to this text. */
  askShown(text: string): void {
    if (text) this.askTextThisTurn.push(text.slice(0, 8000));
  }

  /** Another conversation: nothing asked, said or approved there carries over. */
  private forgetConversation(): void {
    this.askTextThisTurn = [];
    this.askedText = '';
    this.userTexts = [];
    this.planLayersOk = new Set();
    this.paramCardAsked = false; // KTI-19
    this.paramCardThisTurn = false;
  }

  /**
   * The params sent to the plugin after the gate let the call through: explode_entities carries user_confirmed only
   * when the user said yes in this turn (the plugin then breaks up existing 3D solids too).
   */
  paramsToSend(tool: string, params: Record<string, unknown>): Record<string, unknown> {
    return applyUserConfirmation(tool, params, this.gateState());
  }

  /** After a tool call: objects it created in this turn are the user's request itself, never "existing" ones. */
  noteResult(tool: string, params: Record<string, unknown>, resp: { ok: boolean; result?: unknown; error?: { message?: string } }): void {
    // the plugin refused until the user says yes (explode of existing 3D solids): the user's next "đồng ý" answers it
    if (refusedForConfirmation(resp)) this.turnAsked = true;
    if (!resp.ok) return;
    this.remindParameterPlan(resp);
    for (const h of createdHandles(tool, params, resp.result)) this.createdThisTurn.add(h);
    // NB-1: objects a crossing window changed are existing objects of this turn's 20-object count
    for (const h of windowChanged(tool, params, resp.result)) if (!this.createdThisTurn.has(h)) this.touchedThisTurn.add(h);
  }

  /**
   * Nâng cấp đợt I3: the safety net of the parameter plan (a reminder, never a refusal). The plugin marks a result
   * "defaults_left_out" when the call left out a parameter of a default number; with ⚙ "Luôn hỏi kế hoạch thông số" on and no plan
   * approved in this turn (the "Làm theo kế hoạch" button, or a typed yes to what Claude asked), the result tells Claude to list those
   * numbers with their sources and ask whether to change them.
   */
  private remindParameterPlan(resp: { result?: unknown }): void {
    const r = resp.result;
    if (typeof r !== 'object' || r === null) return;
    const d = r as Record<string, unknown>;
    // KTI-19: only a parameter plan approves the numbers: its button, or a typed yes answering it (not the yes of a confirmation
    // card, not "Làm" on a card with steps only, not "ok" to another question)
    const approved = this.lastPlan === 'approved_numbers'
      || (this.paramCardAsked && this.lastConfirm === undefined && this.lastPlan === undefined && isConfirmation(this.lastUser) && this.answersQuestion);
    // Test & sửa I3: plan_mismatch compares with the last plan card; without an approval in this turn that card is an older,
    // unapproved or finished plan (a later request): the comparison would only mislead Claude
    if (!approved && 'plan_mismatch' in d) delete d.plan_mismatch;
    if (!this.paramPlanOn || d.defaults_left_out !== true || 'parameter_plan_reminder' in d) return;
    if (approved) return;
    d.parameter_plan_reminder = PARAMETER_PLAN_REMINDER;
  }

  /** Options handed to query(); exported for tests and documentation. */
  buildOptions(resume?: string): Options {
    const server = createCadServer(this.cfg.bridge, this.cfg.version, (req) => {
      if (req.type === 'suggestions') this.toolSuggested = true;
      if (req.type === 'confirm_request' || req.type === 'plan_request') this.turnAsked = true; // a card asks too
      if (req.type === 'confirm_request') this.cardShown(req.id, req.handles, req.text);
      if (req.type === 'plan_request') this.askShown([req.summary, ...req.steps].join('\n'));
      // KTI-19: whether the turn's last card is a parameter plan (a confirmation card or a steps-only plan after it replaces it)
      if (req.type === 'confirm_request' || req.type === 'plan_request') this.paramCardThisTurn = req.type === 'plan_request' && Array.isArray(req.parameters) && req.parameters.length > 0;
      this.cfg.emit(req);
    }, this.planTools, this.servicePlan, this.workMode ? '2d3d' : undefined, !this.deferTools);
    this.loadedPlanKey = planKey(this.servicePlan, this.planTools, this.workMode);
    if (this.servicePlan) this.cfg.log(`service plan: ${this.servicePlan}${this.workMode ? ` (work mode ${this.workMode} of Full)` : ''}${this.planTools ? ` (${this.planTools.length} tools)` : ''}`);
    const plugin = prepareSkillsPlugin(this.cfg.skillsDir, this.cfg.workDir, this.chatSkills, this.servicePlan);
    this.loadedSkillsKey = skillsKey(this.chatSkills);
    if (plugin) this.cfg.log(`skills loaded: ${plugin.skills.join(', ') || '(none)'}`);

    const options: Options = {
      cwd: this.cfg.workDir,
      systemPrompt: systemPromptFor(this.servicePlan, this.workMode, this.deferTools, language()),
      model: this.cfg.model,
      fallbackModel: this.cfg.fallbackModel,
      ...(this.cfg.effort ? { effort: this.cfg.effort as Options['effort'] } : {}),
      mcpServers: { [MCP_SERVER_NAME]: server },
      strictMcpConfig: true,
      // Base tool set: only Read (to read skill files), Skill and ToolSearch (F4: loads the schema of a deferred CAD tool).
      // Everything CAD comes from our MCP server.
      tools: this.deferTools ? ['Read', 'Skill', 'ToolSearch'] : ['Read', 'Skill'],
      disallowedTools: DISALLOWED_BUILTINS,
      // Auto-allow our tools; Read ONLY inside the generated skills plugin (relative to cwd = workDir).
      // Anything else is denied without prompting (dontAsk): text inside a received drawing cannot make
      // Claude read credentials or other files of this PC.
      allowedTools: [`mcp__${MCP_SERVER_NAME}`, `mcp__${MCP_SERVER_NAME}__*`, `Read(./${SKILLS_PLUGIN_NAME}/**)`, 'Skill', ...(this.deferTools ? ['ToolSearch'] : [])],
      permissionMode: 'dontAsk',
      permissionPrompts: 'none',
      // Isolation: ignore ~/.claude settings, CLAUDE.md, project MCP configs.
      settingSources: [],
      plugins: plugin ? [{ type: 'local', path: plugin.pluginDir, skipMcpDiscovery: true }] : [],
      // Only the ClaudeCAD skills — not whatever else is installed for Claude Code on this machine.
      skills: plugin ? plugin.skills.map((s) => `${SKILLS_PLUGIN_NAME}:${s}`) : [],
      includePartialMessages: true,
      // predicted next prompt after each turn → a next-step button (nearly free: rides the prompt cache)
      promptSuggestions: true,
      persistSession: true,
      stderr: (data) => this.cfg.log(`[claude] ${data.trimEnd()}`),
      // F4: tool search on: only ALWAYS_LOADED_TOOLS (+ the card tools) are sent in full, the rest by name
      env: { ...process.env, CLAUDE_AGENT_SDK_CLIENT_APP: `claudecad/${this.cfg.version}`, ENABLE_TOOL_SEARCH: this.deferTools ? TOOL_SEARCH : 'false' },
    };
    if (resume) options.resume = resume;
    return options;
  }

  private ensureStarted(): void {
    if (this.q) return;
    const gen = ++this.generation;
    const input = new InputQueue<SDKUserMessage>();
    const queryFn = this.cfg.queryFn ?? sdkQuery;
    // After an unexpected end of the Claude process (or when switching back to a
    // drawing) we resume the same conversation.
    const resume = this.sessionId;
    this.resuming = !!resume;
    this.gotInit = false;
    this.staleResults = 0; // results of an older Claude process never reach this one
    const q = queryFn({ prompt: input, options: this.buildOptions(resume) });
    this.q = q;
    this.input = input;
    void this.consume(q, gen);
  }

  /**
   * Nâng cấp đợt F4: starts the Claude process now with the plan, work mode and skills the next message will carry, so
   * the first message does not wait for it. Nothing is sent to Claude, so no tokens are used. A message with another
   * plan / mode / skills restarts it as before (resumed conversation); a running turn or process is left alone.
   */
  prewarm(msg: PrewarmMessage): void {
    this.prewarmWanted = true;
    if (this.turnActive) return;
    // nâng cấp đợt H9: a waiting process with the other language is started again with the new instruction
    const langChanged = language() !== (msg.context?.language === 'en' ? 'en' : 'vi');
    setLanguage(msg.context?.language);
    if (this.q && langChanged && this.prewarmOnly) this.closeQuery();
    if (this.q) {
      // nâng cấp đợt F5: only ⚙ "Nạp gọn lệnh" changed while a process waits: start it again with the new tool set
      if (!this.prewarmOnly || (msg.context?.defer_tools !== false) === this.paletteDefer) return;
      this.applyPaletteDefer(msg.context);
    } else this.applyPaletteDefer(msg.context);
    const plan = msg.context?.service_plan;
    if (plan) {
      this.servicePlan = plan;
      this.planTools = msg.context?.plan_tools;
      this.workMode = msg.context?.work_mode;
    }
    if (msg.skills) this.chatSkills = msg.skills;
    this.startPrewarmed();
  }

  /** True while a prewarmed process waits for its first message (tests, logs). */
  get prewarmed(): boolean {
    return !!this.q && this.prewarmOnly;
  }

  private startPrewarmed(): void {
    try {
      this.ensureStarted();
      this.prewarmOnly = true;
      this.cfg.log('prewarm: Claude process started, waiting for the first message (no request sent)');
    } catch (err) {
      this.cfg.log(`prewarm failed: ${(err as Error).message}`);
    }
  }

  /** A prewarmed process is wanted and none runs: start one after RetryMs (a crash loop stops at MaxRestarts). */
  private schedulePrewarm(): void {
    if (!this.prewarmWanted || this.prewarmTimer || this.prewarmRestarts > PREWARM.MaxRestarts) return;
    this.prewarmTimer = setTimeout(() => {
      this.prewarmTimer = undefined;
      if (this.q || this.turnActive) return;
      this.startPrewarmed();
    }, PREWARM.RetryMs);
    this.prewarmTimer.unref?.();
  }

  /** Sends one user turn (plain text form, kept for callers and tests). */
  send(text: string, drawing?: string): void {
    this.sendMessage({ type: 'user_message', text, ...(drawing ? { drawing } : {}) });
  }

  /** Sends one user turn with attachments / context from the palette. */
  sendMessage(msg: UserMessage): void {
    resetTraceViews(); // nâng cấp đợt G5: the looks at a traced picture are counted per request
    if (this.turnActive) {
      // The plugin only sends when it considers the previous turn over (e.g. it force-ended a
      // turn after Stop). Abandon that turn here too instead of rejecting the new message,
      // otherwise the palette would wait forever for a turn_end.
      this.cfg.log('new message while a turn is active: abandoning the previous turn');
      this.cfg.onCancel?.();
      // its result (if any) comes before the next turn's "init", which resets the count
      this.staleResults++;
      void this.q?.interrupt().catch(() => {});
      this.turnActive = false;
      this.cancelRequested = false;
      this.textBlockOpen = false;
    }
    // Skills per chat: the skill list is fixed when a Claude process starts, so a changed list ("−" / "+" in
    // the palette, or another drawing's chat) restarts it — resuming the SAME conversation, context kept.
    // Service plan: the tools and the system prompt are fixed when a Claude process starts → a changed plan
    // restarts it, resuming the same conversation. A message without a plan (older plugin) keeps the last one.
    this.applyPaletteDefer(msg.context); // nâng cấp đợt F5
    // nâng cấp đợt H9: no language key = Vietnamese (the palette sends "en" only); a change restarts the process below
    setLanguage(msg.context?.language);
    if (this.q && this.loadedPlanKey !== undefined && !this.loadedPlanKey.endsWith(`|${language()}`)) this.closeQuery();
    const plan = msg.context?.service_plan;
    if (plan) {
      const tools = msg.context?.plan_tools;
      // F1: a switched work mode changes the plan key too → the same restart (resumed conversation) as a changed plan
      const mode = msg.context?.work_mode;
      if (this.q && this.loadedPlanKey !== planKey(plan, tools, mode)) this.closeQuery();
      this.servicePlan = plan;
      this.planTools = tools;
      this.workMode = mode;
    }
    let removed: string[] = [];
    let added: string[] = [];
    // the "−" / "+" note is about the skills Claude really has: the chat's list filtered by the plan (a 3D skill
    // added on a 2D machine is not loaded, so it is not "added"; a 2D skill the new 3D plan drops is "removed")
    const usable = msg.skills ? skillsForPlan(this.cfg.skillsDir, msg.skills, this.servicePlan) : undefined;
    if (msg.skills) {
      if (this.q && this.loadedSkillsKey !== skillsKey(msg.skills)) this.closeQuery();
      this.chatSkills = msg.skills;
      const prev = (this.sessionId ? this.skillsBySession.get(this.sessionId) : undefined) ?? this.lastSentSkills;
      if (prev) {
        removed = prev.filter((x) => !usable!.includes(x));
        added = usable!.filter((x) => !prev.includes(x));
      }
    }
    try {
      this.ensureStarted();
    } catch (err) {
      this.cfg.emit({ type: 'turn_end', error: tr('Không khởi tạo được phiên Claude: {0}', (err as Error).message) });
      return; // the list is remembered only once Claude really started with it (the note is not lost)
    }
    this.prewarmOnly = false;
    this.prewarmRestarts = 0;
    if (usable) {
      this.lastSentSkills = usable;
      if (this.sessionId) this.skillsBySession.set(this.sessionId, usable);
    }
    this.turnActive = true;
    this.cancelRequested = false;
    // this message answers what the previous turn asked; a previous turn that produced nothing (usage limit,
    // error) asked nothing new: what it answered (e.g. a resent "đồng ý") still stands
    // what the previous turn's cards asked (an empty turn keeps what the earlier one asked, like answersQuestion below)
    if (this.turnAsked || this.turnHadText) this.askedText = this.askTextThisTurn.join('\n');
    // KTI-19: the previous turn ended on a parameter plan card; an empty turn keeps what the earlier one asked
    if (this.turnAsked || this.turnHadText || this.paramCardThisTurn) this.paramCardAsked = this.paramCardThisTurn;
    this.paramCardThisTurn = false;
    this.askTextThisTurn = [];
    this.answersQuestion = this.turnAsked || (!this.turnHadText && this.answersQuestion);
    this.turnAsked = false;
    this.turnHadText = false;
    this.touchedThisTurn = new Set();
    this.createdThisTurn = new Set();
    this.lastPlan = msg.plan;
    this.turnErrorCode = undefined;
    this.toolSuggested = false;
    this.suggestionsOn = msg.context?.suggestions !== false;
    this.paramPlanOn = msg.context?.param_plan !== false; // nâng cấp đợt I3
    this.lastUser = msg.text;
    this.lastConfirm = msg.confirm;
    // the Đồng ý button of a card: exactly its handles are approved (an older plugin sends no id: the last card shown)
    const cardId = msg.confirm === 'yes' ? (msg.confirm_id ?? this.lastCardId) : undefined;
    this.cardConfirmed = cardId && this.cards.has(cardId) ? new Set(this.cards.get(cardId)) : undefined;
    // the Đồng ý button of a card approves that card's text (also an older card's); other turns answer the previous turn's cards
    if (cardId && this.cardTexts.has(cardId)) this.askedText = this.cardTexts.get(cardId)!;
    this.userTexts.push((msg.text ?? '').slice(0, 4000));
    while (this.userTexts.length > 40) this.userTexts.shift();
    this.turnId = msg.turn_id;
    this.pending = msg;
    this.input!.push(toSdkUserMessage({
      ...msg,
      ...(removed.length ? { skills_removed: removed } : {}),
      ...(added.length ? { skills_added: added } : {}),
    }));
  }

  /** Model / effort from the palette's settings; applied live when a query is running. */
  async setOptions(opts: { model?: string; effort?: string }): Promise<void> {
    // "default" = back to the configured model / the model's own default effort
    const model = opts.model === 'default' ? this.defaultModel : opts.model;
    const resetEffort = opts.effort === 'default';
    if (opts.model) this.cfg.model = model;
    if (opts.effort) this.cfg.effort = resetEffort ? undefined : opts.effort;
    const q = this.q;
    if (q) {
      try {
        if (opts.model) await q.setModel(model);
        if (opts.effort) await q.applyFlagSettings({ effortLevel: (resetEffort ? null : opts.effort) as never });
      } catch (err) {
        this.cfg.log(`set_options failed live, will apply on next session: ${(err as Error).message}`);
        if (!this.turnActive) {
          this.closeQuery(); // next message starts a query with the new options (resumed)
          this.schedulePrewarm(); // F4
        }
      }
    }
    this.cfg.emit({ type: 'options', ...(this.cfg.model ? { model: this.cfg.model } : {}), ...(this.cfg.effort ? { effort: this.cfg.effort } : {}) });
  }

  /**
   * Skills changed in the palette. The skill list is fixed when a Claude process starts, so
   * the next message starts a new process that resumes the SAME conversation (context kept)
   * with the new skills. During a turn this waits until the turn ends.
   */
  reloadSkills(): void {
    if (this.turnActive) this.reloadPending = true;
    else {
      this.closeQuery(); // sessionId is kept → resumed on the next message
      this.schedulePrewarm(); // F4
    }
    const loaded = skillsForPlan(this.cfg.skillsDir, this.chatSkills ? librarySkills(this.cfg.skillsDir).filter((x) => this.chatSkills!.includes(x)) : enabledSkills(this.cfg.skillsDir), this.servicePlan);
    this.cfg.emit({ type: 'skills_reloaded', skills: loaded });
  }

  /** Per-drawing conversations: continue the given session (or a fresh one) on the next message. */
  switchTo(sessionId: string | undefined): void {
    if (this.turnActive) {
      this.cfg.onCancel?.();
      this.finishTurn({ cancelled: true });
    }
    this.closeQuery();
    this.turnActive = false;
    this.turnAsked = false;
    this.answersQuestion = false; // another conversation: nothing asked there carries over
    this.forgetConversation();
    this.turnHadText = true;
    // the list that conversation was last sent (its "−" / "+" note stays right); unknown → no note
    this.lastSentSkills = sessionId ? this.skillsBySession.get(sessionId) : undefined;
    this.sessionId = sessionId;
    this.schedulePrewarm(); // F4: the other drawing's conversation waits ready too
  }

  /** Stop button: interrupts the running turn cleanly (spec §5). */
  async cancel(): Promise<void> {
    if (!this.turnActive || !this.q) return;
    this.cancelRequested = true;
    this.cfg.onCancel?.();
    const gen = this.generation;
    try {
      await this.q.interrupt();
    } catch (err) {
      this.cfg.log(`interrupt failed: ${(err as Error).message}`);
    }
    // The SDK normally ends the turn with a result message; make sure the UI is released.
    setTimeout(() => {
      if (gen === this.generation && this.turnActive && this.cancelRequested) {
        // the interrupted turn's result may still come: it must not end the user's next turn
        this.staleResults++;
        this.finishTurn({ cancelled: true });
      }
    }, 3000).unref?.();
  }

  /** New chat: drop the conversation and start a fresh one on the next message. */
  reset(): void {
    if (this.turnActive) {
      this.cfg.onCancel?.();
      this.finishTurn({ cancelled: true });
    }
    this.closeQuery();
    this.sessionId = undefined;
    this.turnActive = false;
    this.turnAsked = false;
    this.answersQuestion = false; // another conversation: nothing asked there carries over
    this.forgetConversation();
    this.turnHadText = true;
    this.lastSentSkills = undefined;
    this.cfg.emit({ type: 'session_reset' });
    this.schedulePrewarm(); // F4: the new chat waits ready too
  }

  close(): void {
    this.prewarmWanted = false;
    if (this.prewarmTimer) clearTimeout(this.prewarmTimer);
    this.prewarmTimer = undefined;
    this.closeQuery();
  }

  private closeQuery(): void {
    this.generation++;
    const q = this.q;
    this.q = undefined;
    this.input?.close();
    this.input = undefined;
    try {
      q?.close();
    } catch {
      /* ignore */
    }
  }

  private async consume(q: Query, gen: number): Promise<void> {
    try {
      for await (const msg of q) {
        if (gen !== this.generation) break;
        this.onMessage(msg);
      }
    } catch (err) {
      if (gen === this.generation) {
        this.cfg.log(`query failed: ${(err as Error).stack ?? err}`);
        if (this.resuming && !this.gotInit && this.pending && this.turnActive) {
          // The saved conversation could not be resumed (deleted / incompatible): start fresh and re-send.
          const msg = this.pending;
          this.cfg.emit({ type: 'agent_error', message: tr('Không khôi phục được cuộc chat cũ của bản vẽ này; tớ bắt đầu cuộc chat mới.') });
          this.q = undefined;
          this.input?.close();
          this.input = undefined;
          this.sessionId = undefined;
          this.turnActive = false;
          this.sendMessage(msg);
          return;
        }
        // F4: a prewarmed process that fails before any message only goes to the log (it is started again)
        if (this.prewarmOnly && !this.turnActive) this.cfg.log('prewarmed Claude process failed before the first message');
        else this.cfg.emit({ type: 'agent_error', message: tr('Phiên Claude bị lỗi: {0}', (err as Error).message) });
      }
    } finally {
      if (gen === this.generation) {
        // The Claude process ended. Next send() starts a new one (resuming the conversation).
        this.q = undefined;
        this.input?.close();
        this.input = undefined;
        if (this.turnActive) this.finishTurn({ error: tr('Tiến trình Claude kết thúc bất thường. Gửi lại yêu cầu để tiếp tục.') });
        // F4: keep one waiting; a process that died before any turn counts towards the restart limit
        if (this.prewarmOnly) this.prewarmRestarts++;
        else this.prewarmRestarts = 0;
        this.prewarmOnly = false;
        if (!this.turnActive) this.schedulePrewarm();
      }
    }
  }

  private finishTurn(end: { error?: string; cancelled?: boolean; usage?: { input_tokens: number; output_tokens: number; session_cost_usd?: number } }): void {
    if (this.textBlockOpen) {
      this.textBlockOpen = false;
      this.cfg.emit({ type: 'agent_text_end' });
    }
    this.turnActive = false;
    this.cancelRequested = false;
    this.cfg.emit({ type: 'turn_end', ...(this.turnId ? { turn_id: this.turnId } : {}), ...end });
    if (this.reloadPending) {
      this.reloadPending = false;
      this.closeQuery();
      this.schedulePrewarm(); // F4
    }
  }

  /** Translates SDK events into palette events (spec §5 "Streaming ra UI"). */
  onMessage(msg: SDKMessage): void {
    switch (msg.type) {
      case 'system':
        if (msg.subtype === 'init') {
          // emitted at the start of every turn: results of abandoned turns all came before it
          this.staleResults = 0;
          if (this.lastSentSkills && !this.skillsBySession.has(msg.session_id)) this.skillsBySession.set(msg.session_id, this.lastSentSkills);
          this.sessionId = msg.session_id;
          this.gotInit = true;
          this.cfg.emit({ type: 'session_info', session_id: msg.session_id, model: msg.model });
          const auth = !msg.apiKeySource || msg.apiKeySource === 'none' || msg.apiKeySource === 'oauth' ? 'Claude login' : 'API key';
          this.initInfo = `${msg.model} · ${auth}`;
          this.cfg.log(
            `init session=${msg.session_id} model=${msg.model} tools=${msg.tools.length} skills=[${(msg.skills ?? []).join(', ')}]`,
          );
          this.cfg.emit({ type: 'ready', info: this.initInfo, version: this.cfg.version });
        }
        return;

      case 'stream_event': {
        if (msg.parent_tool_use_id) return; // subagent output is not shown
        const ev = msg.event;
        if (ev.type === 'content_block_delta' && ev.delta.type === 'text_delta') {
          this.textBlockOpen = true;
          this.turnHadText = true;
          if (ev.delta.text.includes('?')) this.turnAsked = true;
          this.cfg.emit({ type: 'agent_text', delta: ev.delta.text });
        } else if (ev.type === 'content_block_stop' && this.textBlockOpen) {
          this.textBlockOpen = false;
          this.cfg.emit({ type: 'agent_text_end' });
        }
        return;
      }

      case 'assistant':
        if (msg.error && msg.parent_tool_use_id === null) {
          this.turnErrorCode = msg.error;
          this.cfg.emit({ type: 'agent_error', message: ERROR_TEXT[msg.error] ? tr(ERROR_TEXT[msg.error]!) : tr('Lỗi từ Claude: {0}', msg.error), code: msg.error });
        }
        return;

      case 'prompt_suggestion': {
        const text = (msg as { suggestion?: string }).suggestion?.trim();
        // Claude's own suggest_next_steps buttons win; none at all when the user turned them off
        if (text && !this.toolSuggested && this.suggestionsOn) this.cfg.emit({ type: 'suggestions', items: [text], source: 'sdk' });
        return;
      }

      case 'rate_limit_event': {
        const i = msg.rate_limit_info;
        this.cfg.emit({
          type: 'rate_limit',
          status: i.status,
          ...(typeof i.utilization === 'number' ? { utilization: i.utilization } : {}),
          ...(typeof i.resetsAt === 'number' ? { resets_at: i.resetsAt } : {}),
          ...(i.rateLimitType ? { limit_type: i.rateLimitType } : {}),
        });
        return;
      }

      case 'result': {
        if (this.staleResults > 0) {
          this.staleResults--; // result of an abandoned turn
          return;
        }
        if (!this.turnActive) return;
        const u = ((msg as unknown as { usage?: Record<string, number> }).usage ?? {}) as Record<string, number>;
        const usage = {
          input_tokens: (u.input_tokens ?? 0) + (u.cache_read_input_tokens ?? 0) + (u.cache_creation_input_tokens ?? 0),
          output_tokens: u.output_tokens ?? 0,
          ...(typeof msg.total_cost_usd === 'number' ? { session_cost_usd: msg.total_cost_usd } : {}),
        };
        this.pending = undefined;
        if (this.cancelRequested) {
          this.finishTurn({ cancelled: true, usage });
        } else if (msg.subtype !== 'success') {
          const why =
            msg.subtype === 'error_max_turns' ? tr('Lượt quá dài (vượt số bước tối đa).') :
            msg.subtype === 'error_max_budget_usd' ? tr('Vượt ngân sách chi phí của lượt.') :
            tr('Lỗi khi thực thi lượt.');
          this.finishTurn({ error: why, usage });
        } else if (msg.is_error && this.turnErrorCode) {
          // the error was already reported (Vietnamese text, login / limit card): no second English card
          this.finishTurn({ usage });
        } else if (msg.is_error) {
          // "success" + is_error: the turn ended on an API error, its text is in result
          const text = typeof msg.result === 'string' && msg.result.trim() ? msg.result.trim().slice(0, 300) : tr('Claude trả về lỗi API.');
          this.finishTurn({ error: text, usage });
        } else {
          this.finishTurn({ usage });
        }
        return;
      }

      default:
        return;
    }
  }
}

/** Same skills in any order → same key; undefined (skills.json) has its own key. */
function skillsKey(list: string[] | undefined): string {
  return list ? [...list].sort().join(',') : '(enabled)';
}

/** Identity of a service plan + its tool list (order-free). */
function planKey(plan?: string, tools?: readonly string[], mode?: string, lang: string = language()): string {
  // nâng cấp đợt H9: the language is in the system prompt too, so a changed language restarts the process (resumed)
  return `${plan ?? ''}|${tools ? [...tools].sort().join(',') : '*'}|${mode ?? ''}|${lang}`;
}
